# {{PRODUCT_NAME}} Release

Build the full release and installer with:

```powershell
{{BUILD_COMMAND}}
```

Final installer file:

`{{INSTALLER_PATH}}`

Upload this file for users to download:

`{{INSTALLER_PATH}}`

Metadata you can change later:

- App name, publisher, version, and description: `{{CSPROJ_PATH}}`
- Executable and installer icon: `{{ICON_PATH}}`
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
