# ScreenCapper Release

Build the full release and installer with:

```powershell
powershell -ExecutionPolicy Bypass -File .\scripts\Build-Release.ps1
```

Final installer file:

`C:\Users\lawle\OneDrive\Desktop\screencapper\release\installer\ScreenCapper-Setup-1.0.0.msi`

Upload this file for users to download:

`C:\Users\lawle\OneDrive\Desktop\screencapper\release\installer\ScreenCapper-Setup-1.0.0.msi`

Metadata you can change later:

- App name, publisher, version, and description: `C:\Users\lawle\OneDrive\Desktop\screencapper\ScreenCapper\ScreenCapper.csproj`
- Executable and installer icon: `C:\Users\lawle\OneDrive\Desktop\screencapper\ScreenCapper\Assets\ScreenCapper.ico`
- Installer license text: `Installer\License.rtf`
- Installer authoring: `Installer\Product.wxs`

Release outputs:

- `release\publish\win-x64` - self-contained publish output
- `release\app\ScreenCapper-win-x64` - portable standalone app folder
- `release\installer` - final MSI installer

Before uploading publicly:

1. Replace the placeholder license text if needed.
2. Update version and publisher metadata in the project file.
3. Code sign the executable and MSI if you want SmartScreen/reputation behavior to be better for end users.
