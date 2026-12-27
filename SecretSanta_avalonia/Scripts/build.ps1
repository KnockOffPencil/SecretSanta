dotnet publish .\SecretSanta_avalonia\SecretSanta_avalonia.csproj `
  -c Release -r linux-x64 --self-contained true `
  -o .\SecretSanta_avalonia\publish-linux

wsl -- dbus-run-session -- bash -lc `
  'mkdir -p "$XDG_RUNTIME_DIR/keyring"; chmod 700 "$XDG_RUNTIME_DIR/keyring"; gnome-keyring-daemon --foreground --components=secrets & sleep 2; /mnt/c/Users/Jeffr/source/repos/SecretSanta/SecretSanta_avalonia/publish-linux/SecretSanta_avalonia'
