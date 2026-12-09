# RememberPassword

RememberPassword adds a **Remember password** checkbox to Valheim's password prompt. Check it when joining a password-protected server. Once the server accepts your connection, the mod saves the password for that server and submits it automatically on future connections.

![Valheim’s Enter Password dialog with an empty password field and the Remember password checkbox beneath it](https://raw.githubusercontent.com/romaindurand/RememberPassword/main/docs/screenshots/password-prompt.png)

If the server reports that the saved password is wrong, the mod forgets it. Join the server again to enter the new password. Other connection errors leave the saved password in place.

## Continue

**Continue** appears directly above **Start Game** when RememberPassword can resume your last character and destination. Launch a world or join a server with the mod to save a session.

Continue opens local worlds in solo mode. For servers, it uses Valheim's usual join flow and submits any saved password automatically. If the character or local world is missing, choose another one through **Start Game**.

## Installation

Install BepInExPack for Valheim and RememberPassword on your Windows or Linux client. For a manual installation, place `RememberPassword.dll` in `BepInEx/plugins/RememberPassword/`. The mod runs entirely on the client. A vanilla server can accept connections as usual.

## Password storage

- **Windows** uses Windows Data Protection. Delete `BepInEx/config/fr.romaindurand.rememberpassword/` in your profile to forget all saved passwords.
- **Linux** uses the session keyring through Secret Service and `libsecret` when available. If the Secret Service provider or `libsecret` is missing, the checkbox says **Remember password (plain text)**. Checking it stores the password without encryption in `$XDG_DATA_HOME/fr.romaindurand.rememberpassword/`, normally `~/.local/share/fr.romaindurand.rememberpassword/`. The directory and files use owner-only permissions. Delete the directory to clear the plain-text passwords. The mod uses the keyring again if one becomes available.

## Changelog

### 1.3.1 (2026-12-06)

- **Continue** appears directly above **Start Game** when the last character and destination can be resumed.

### 1.3.0 (2026-12-02)

- Added **Continue** to reopen your last solo world or rejoin your last server with the same character.
- Added Linux support. Passwords use the session keyring when available, with an explicit plain-text option when it is unavailable.

### 1.1.0 (2026-12-02)

- Added **Remember password** on Windows. The mod saves accepted passwords per server and fills them in automatically on future connections. It clears a saved password if the server rejects it as incorrect.
