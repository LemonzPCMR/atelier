//! OS-keychain storage for secrets (Windows Credential Manager via `keyring`).
//!
//! Used for the 90-day refresh token — keeping it in the plain-text
//! plugin-store settings.json was a known security gap. The frontend falls
//! back to the plugin store only when these commands are unavailable
//! (plain-browser dev without the Tauri bridge).

const SERVICE: &str = "com.feelgood.atelier";

fn entry(key: &str) -> Result<keyring::Entry, String> {
    keyring::Entry::new(SERVICE, key).map_err(|e| e.to_string())
}

#[tauri::command]
pub fn secret_set(key: String, value: String) -> Result<(), String> {
    entry(&key)?.set_password(&value).map_err(|e| e.to_string())
}

#[tauri::command]
pub fn secret_get(key: String) -> Result<Option<String>, String> {
    match entry(&key)?.get_password() {
        Ok(value) => Ok(Some(value)),
        Err(keyring::Error::NoEntry) => Ok(None),
        Err(e) => Err(e.to_string()),
    }
}

#[tauri::command]
pub fn secret_delete(key: String) -> Result<(), String> {
    match entry(&key)?.delete_credential() {
        Ok(()) | Err(keyring::Error::NoEntry) => Ok(()),
        Err(e) => Err(e.to_string()),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    #[ignore = "requires an unlocked native credential store"]
    fn native_keyring_roundtrip() {
        let key = format!("ci-test-{}-{}", std::process::id(), std::time::SystemTime::now().duration_since(std::time::UNIX_EPOCH).unwrap().as_nanos());
        let value = "atelier-ci-test-value".to_string();
        assert_eq!(secret_get(key.clone()).unwrap(), None);
        secret_set(key.clone(), value.clone()).unwrap();
        let read = secret_get(key.clone());
        let deleted = secret_delete(key.clone());
        assert_eq!(read.unwrap(), Some(value));
        deleted.unwrap();
        assert_eq!(secret_get(key).unwrap(), None);
    }
}
