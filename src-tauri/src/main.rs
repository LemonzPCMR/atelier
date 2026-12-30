// Prevents additional console window on Windows in release, DO NOT REMOVE!!
#![cfg_attr(not(debug_assertions), windows_subsystem = "windows")]

#[cfg(target_os = "linux")]
fn configure_appimage_backend() {
    // linuxdeploy's GTK hook forces X11 before starting the executable.
    // Override it only inside an AppImage, before Tauri initializes GTK.
    if std::env::var_os("APPIMAGE").is_none() {
        return;
    }
    let backend = std::env::var("ATELIER_GDK_BACKEND").ok().filter(|v| {
        matches!(v.as_str(), "x11" | "wayland" | "wayland,x11")
    });
    let backend = backend.or_else(|| {
        let wayland = std::env::var_os("WAYLAND_DISPLAY").filter(|v| !v.is_empty());
        wayland.map(|_| "wayland,x11".to_owned())
    });
    if let Some(backend) = backend {
        // SAFETY: main calls this before starting Tauri or application threads.
        unsafe { std::env::set_var("GDK_BACKEND", backend) };
    }
}

fn main() {
    #[cfg(target_os = "linux")]
    configure_appimage_backend();
    atelier_lib::run()
}
