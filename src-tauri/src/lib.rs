mod logging;
mod secrets;
mod sidecar;

use serde::Serialize;
use tauri::Manager;

#[derive(Serialize)]
#[serde(rename_all = "camelCase")]
struct DeviceInfo {
    name: String,
    platform: String,
    app_version: String,
}

/// Extract Steam library paths from modern libraryfolders.vdf.
fn steam_library_paths(vdf: &str) -> Vec<std::path::PathBuf> {
    vdf.lines().filter_map(|line| {
        let line = line.trim().strip_prefix("\"path\"")?.trim();
        let value = line.strip_prefix('"')?.strip_suffix('"')?;
        Some(std::path::PathBuf::from(value.replace("\\\\", "\\").replace("\\\"", "\"")))
    }).collect()
}

fn find_legacy_gta(roots: &[std::path::PathBuf]) -> Option<std::path::PathBuf> {
    for root in roots {
        let mut libraries = vec![root.clone()];
        if let Ok(vdf) = std::fs::read_to_string(root.join("steamapps/libraryfolders.vdf")) {
            libraries.extend(steam_library_paths(&vdf));
        }
        for library in libraries {
            let candidate = library.join("steamapps/common/Grand Theft Auto V");
            if candidate.join("update/update.rpf").is_file() && candidate.join("x64a.rpf").is_file() {
                return Some(candidate);
            }
        }
    }
    None
}

/// Suggest a Steam Legacy installation on Linux without modifying settings.
#[tauri::command]
fn suggest_gta_path() -> Option<String> {
    if !cfg!(target_os = "linux") { return None; }
    let home = std::path::PathBuf::from(std::env::var_os("HOME")?);
    let mut roots = vec![
        home.join(".local/share/Steam"),
        home.join(".steam/steam"),
        home.join(".var/app/com.valvesoftware.Steam/.local/share/Steam"),
    ];
    if let Some(data) = std::env::var_os("XDG_DATA_HOME") {
        roots.push(std::path::PathBuf::from(data).join("Steam"));
    }
    find_legacy_gta(&roots).map(|path| path.to_string_lossy().into_owned())
}

#[cfg(test)]
mod gta_detection_tests {
    use super::*;

    #[test]
    fn steam_library_paths_with_spaces() {
        let vdf = "\"libraryfolders\"\n{\n\"0\"\n{\n\"path\" \"/mnt/Games SSD/SteamLibrary\"\n}\n}";
        assert_eq!(steam_library_paths(vdf), vec![std::path::PathBuf::from("/mnt/Games SSD/SteamLibrary")]);
    }
}


/// Launch the host browser without passing AppImage libraries to host programs.
#[tauri::command]
async fn open_auth_browser(app: tauri::AppHandle, url: String) -> Result<(), String> {
    let parsed = tauri::Url::parse(&url).map_err(|_| "Invalid login URL".to_string())?;
    if !matches!(parsed.scheme(), "http" | "https") || parsed.host_str().is_none()
        || !parsed.username().is_empty() || parsed.password().is_some() {
        return Err("Invalid login URL".into());
    }
    #[cfg(target_os = "linux")]
    if let Some(appdir) = std::env::var_os("APPDIR") {
        let root = std::path::PathBuf::from(appdir);
        let mut command = std::process::Command::new("/usr/bin/xdg-open");
        command.arg(parsed.as_str());
        for key in ["PATH", "LD_LIBRARY_PATH", "XDG_DATA_DIRS", "QT_PLUGIN_PATH"] {
            if let Some(value) = std::env::var_os(key) {
                let paths: Vec<_> = std::env::split_paths(&value)
                    .filter(|path| !path.starts_with(&root) && path.is_absolute()).collect();
                if paths.is_empty() { command.env_remove(key); }
                else if let Ok(value) = std::env::join_paths(paths) { command.env(key, value); }
            }
        }
        for key in ["LD_PRELOAD", "GTK_PATH", "GTK_EXE_PREFIX", "GTK_DATA_PREFIX",
            "GIO_EXTRA_MODULES", "GIO_MODULE_DIR", "GSETTINGS_SCHEMA_DIR",
            "GDK_PIXBUF_MODULE_FILE", "GDK_PIXBUF_MODULEDIR", "GDK_BACKEND",
            "GTK_THEME", "APPDIR", "APPIMAGE", "ARGV0"] {
            command.env_remove(key);
        }
        // Do not log the URL or child output: it contains OAuth callback details.
        command.stdin(std::process::Stdio::null())
            .stdout(std::process::Stdio::null()).stderr(std::process::Stdio::null());
        let mut child = command.spawn().map_err(|e| format!("Host URL launcher failed: {e}"))?;
        tauri::async_runtime::spawn_blocking(move || {
            match child.wait() {
                Ok(status) if status.success() => tracing::info!("host URL launcher exited successfully"),
                Ok(status) => tracing::warn!(%status, "host URL launcher failed"),
                Err(error) => tracing::warn!(%error, "host URL launcher wait failed"),
            }
        });
        tracing::info!("host URL launcher started with sanitized AppImage environment");
        return Ok(());
    }
    use tauri_plugin_opener::OpenerExt;
    app.opener().open_url(parsed.as_str(), None::<&str>).map_err(|e| e.to_string())
}

/// Basic device metadata used for the auth device-exchange payload.
#[tauri::command]
fn get_device_info(app: tauri::AppHandle) -> DeviceInfo {
    let name = std::env::var("COMPUTERNAME")
        .or_else(|_| std::env::var("HOSTNAME"))
        .unwrap_or_else(|_| "Unknown device".into());
    DeviceInfo {
        name,
        platform: std::env::consts::OS.into(),
        app_version: app.package_info().version.to_string(),
    }
}

/// Forward a frontend log line into the tracing pipeline (target `webview`),
/// so React logs land in the same console + rotating log files as Rust logs.
#[tauri::command]
fn frontend_log(level: String, message: String, context: Option<serde_json::Value>) {
    let context = context.map(|c| c.to_string());
    let context = context.as_deref().unwrap_or("");
    match level.as_str() {
        "error" => tracing::error!(target: "webview", %context, "{message}"),
        "warn" => tracing::warn!(target: "webview", %context, "{message}"),
        "debug" => tracing::debug!(target: "webview", %context, "{message}"),
        _ => tracing::info!(target: "webview", %context, "{message}"),
    }
}

/// Where the rotating log files live — shown in the settings screen.
#[tauri::command]
fn get_log_dir(app: tauri::AppHandle) -> Option<String> {
    app.path().app_log_dir().ok().map(|p| p.display().to_string())
}

/// Logical inner size of the log window — kept in sync with the builder below
/// so the placement math knows how wide the window will be.
const LOG_WINDOW_SIZE: (f64, f64) = (980.0, 560.0);

/// Logical top-left for a log window docked beside the main window: right of
/// it when the monitor has room, else left. `None` when the geometry can't be
/// read or neither side fits — the OS then places the window itself.
fn beside_main_window(app: &tauri::AppHandle) -> Option<(f64, f64)> {
    const GAP: f64 = 12.0;

    let main = app.get_webview_window("main")?;
    let scale = main.scale_factor().ok()?;
    let pos = main.outer_position().ok()?.to_logical::<f64>(scale);
    let size = main.outer_size().ok()?.to_logical::<f64>(scale);

    // Monitor bounds keep the window on-screen; unknown monitor = no clamp.
    let (min_x, max_x) = match main.current_monitor().ok().flatten() {
        Some(monitor) => {
            let m_pos = monitor.position().to_logical::<f64>(scale);
            let m_size = monitor.size().to_logical::<f64>(scale);
            (m_pos.x, m_pos.x + m_size.width)
        }
        None => (f64::MIN, f64::MAX),
    };

    let right = pos.x + size.width + GAP;
    let left = pos.x - LOG_WINDOW_SIZE.0 - GAP;
    if right + LOG_WINDOW_SIZE.0 <= max_x {
        Some((right, pos.y))
    } else if left >= min_x {
        Some((left, pos.y))
    } else {
        None
    }
}

/// Opens (or focuses) the live log console as its OWN window.
/// MUST be async: synchronous window creation deadlocks the main event loop
/// on Windows (documented wry/Tauri gotcha) — the new webview stays white
/// and window dragging breaks while it is open.
#[tauri::command]
async fn open_log_window(app: tauri::AppHandle) -> Result<(), String> {
    if let Some(window) = app.get_webview_window("logs") {
        let _ = window.show();
        let _ = window.unminimize();
        let _ = window.set_focus();
        return Ok(());
    }

    // Plain app URL — the frontend decides what to render from the WINDOW
    // LABEL (query strings in WebviewUrl::App get path-encoded and 404).
    let mut builder = tauri::WebviewWindowBuilder::new(
        &app,
        "logs",
        tauri::WebviewUrl::App("index.html".into()),
    )
    // Neutral until the webview knows the UI language (see log-window.tsx).
    .title("atelier")
    .inner_size(LOG_WINDOW_SIZE.0, LOG_WINDOW_SIZE.1)
    .min_inner_size(640.0, 320.0)
    .decorations(cfg!(target_os = "linux"))
    .transparent(cfg!(target_os = "windows"));

    // Dock it BESIDE the main window (right, else left if that would leave the
    // monitor) so build progress is readable next to the build dialog. Only on
    // creation — a window the user moved keeps its place when re-focused.
    if !(cfg!(target_os = "linux") && std::env::var_os("WAYLAND_DISPLAY").is_some()) {
    if let Some((x, y)) = beside_main_window(&app) {
        builder = builder.position(x, y);
    }
    }

    let window = builder.build().map_err(|e| e.to_string())?;

    // Same glass look as the main window.
    #[cfg(target_os = "windows")]
    {
    use tauri::window::{Effect, EffectsBuilder};
    let _ = window.set_effects(
        EffectsBuilder::new()
            .effect(Effect::Acrylic)
            .effect(Effect::Tabbed)
            .effect(Effect::Mica)
            .effect(Effect::Blur)
            .build(),
    );
    }
    #[cfg(not(target_os = "windows"))]
    let _ = window;
    Ok(())
}

#[cfg_attr(mobile, tauri::mobile_entry_point)]
pub fn run() {
    let app = tauri::Builder::default()
        // single-instance must be the first registered plugin
        .plugin(tauri_plugin_single_instance::init(|app, _args, _cwd| {
            if let Some(window) = app.get_webview_window("main") {
                let _ = window.show();
                let _ = window.unminimize();
                let _ = window.set_focus();
            }
        }))
        .plugin(tauri_plugin_opener::init())
        .plugin(tauri_plugin_shell::init())
        .plugin(tauri_plugin_dialog::init())
        .plugin(tauri_plugin_fs::init())
        .plugin(tauri_plugin_store::Builder::default().build())
        .plugin(tauri_plugin_process::init())
        // In-app auto-updater. Checks the GitHub-releases `latest.json`, verifies
        // the downloaded installer against the bundled public key, then runs it.
        // Relaunch after install goes through the process plugin above.
        .plugin(tauri_plugin_updater::Builder::new().build())
        .plugin(tauri_plugin_oauth::init())
        .manage(sidecar::SidecarState::new())
        .invoke_handler(tauri::generate_handler![
            sidecar::get_sidecar_info,
            sidecar::restart_sidecar,
            get_device_info,
            open_auth_browser,
            suggest_gta_path,
            frontend_log,
            get_log_dir,
            open_log_window,
            logging::get_log_buffer,
            logging::set_log_stream,
            secrets::secret_set,
            secrets::secret_get,
            secrets::secret_delete
        ])
        .setup(|app| {
            logging::init(app.handle());
            tracing::info!(version = %app.package_info().version, "atelier starting");

            // Re-apply the window effects at runtime and LOG the result — the
            // declarative config gives no feedback when an effect silently
            // fails on a given Windows build.
            #[cfg(target_os = "windows")]
            if let Some(window) = app.get_webview_window("main") {
                use tauri::window::{Effect, EffectsBuilder};
                let effects = EffectsBuilder::new()
                    .effect(Effect::Acrylic)
                    .effect(Effect::Tabbed)
                    .effect(Effect::Mica)
                    .effect(Effect::Blur)
                    .build();
                match window.set_effects(effects) {
                    Ok(()) => tracing::info!("window effects applied (acrylic/tabbed/mica/blur)"),
                    Err(e) => tracing::warn!("window effects could not be applied: {e}"),
                }
            }

            sidecar::spawn_sidecar(app.handle());
            Ok(())
        })
        .build(tauri::generate_context!())
        .expect("error while building tauri application");

    app.run(|app_handle, event| match event {
        tauri::RunEvent::Exit => {
            tracing::info!("app exiting — killing sidecar");
            // Make sure the sidecar process dies with the app.
            let state = app_handle.state::<sidecar::SidecarState>();
            state.kill_child();
        }
        // Backstop: stop streaming log events when the log window dies
        // without unmounting cleanly (e.g. killed via taskbar).
        tauri::RunEvent::WindowEvent {
            label,
            event: tauri::WindowEvent::Destroyed,
            ..
        } => {
            if label == "main" {
                tracing::info!("main window destroyed — closing secondary windows");
                for (name, window) in app_handle.webview_windows() {
                    if name != "main" {
                        if let Err(error) = window.destroy() {
                            tracing::warn!(%name, %error, "secondary window destruction failed");
                        }
                    }
                }
                app_handle.exit(0);
            }
            if let Some(stream) = app_handle.try_state::<std::sync::Arc<logging::LogStream>>() {
                stream.unsubscribe(&label);
            }
        }
        _ => {}
    });
}
