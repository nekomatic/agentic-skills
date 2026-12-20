# Options Pages (`DialogPage`), Profiles, and Fonts & Colors

Visual Studio integrates extension settings into **Tools -> Options** and
supports roaming/import-export profiles plus customizable editor colors under
**Fonts and Colors**. Several subtle COM and attribute rules govern these
registrations.

## Classic `DialogPage` and CVST `BaseOptionPage<T>`

- Classic VSSDK options pages inherit `Microsoft.VisualStudio.Shell.DialogPage`
  (or `Community.VisualStudio.Toolkit.BaseOptionPage<TModel>` wrapping a
  `BaseOptionModel<T>`).
- **Mandatory `[ComVisible(true)]` (`CVST002`)**: Visual Studio instantiates
  options pages through COM. Omitting `[ComVisible(true)]` causes Tools ->
  Options activation to fail at runtime with a generic error panel.
- Mark options classes `public` with a parameterless constructor.
- Decorate the `AsyncPackage` / `ToolkitPackage` class with matching
  `[ProvideOptionPage]` and optionally `[ProvideProfile]`:

```csharp
[ProvideOptionPage(typeof(OptionsProvider.GeneralOptions), "My Extension", "General", 0, 0, true)]
[ProvideProfile(typeof(OptionsProvider.GeneralOptions), "My Extension", "General", 0, 0, true)]
public sealed class SettingsPackage : ToolkitPackage
{
}

internal static partial class OptionsProvider
{
    [ComVisible(true)]
    public sealed class GeneralOptions : BaseOptionPage<GeneralSettings>
    {
    }
}

public sealed class GeneralSettings : BaseOptionModel<GeneralSettings>
{
    [Category("Behavior")]
    [DisplayName("Enable live preview")]
    [Description("Updates the summary pane while typing.")]
    [DefaultValue(true)]
    public bool EnableLivePreview { get; set; } = true;
}
```

## Registration Checks (`CVST003` & `CVST004`)

- `CVST003` verifies the type passed to `[ProvideOptionPage(typeof(...))]`
  inherits `DialogPage` (or `BaseOptionPage<T>`).
- `CVST004` verifies the type passed to `[ProvideProfile(typeof(...))]`
  matches a valid `DialogPage` / `IProfileManager`.
- Use `BaseOptionModel<T>.GetLiveInstanceAsync()` (or `GeneralSettings.Instance`
  safely) instead of blocking the UI thread on registry reads.

## Serialization & Thread Safety

- Store only simple serializable properties (`bool`, `int`, `string`, `enum`,
  `string[]`, `Color`, `DateTime`) or override `SerializeValue` /
  `DeserializeValue` explicitly.
- Avoid persisting secrets or API tokens inside `DialogPage` / VS settings
  stores (they sync across profiles and write plain text in `.vssettings`).
  Use OS credential storage (Windows Credential Manager / DPAPI) instead.
- Raise `Saved` events safely without `async void`; delegate async reactions to
  `JTF.RunAsync(...).FileAndForget(...)`.

## Fonts & Colors Attributes (`CVST006`--`CVST010`)

When registering custom tool-window or editor colors via CVST:

- Assign explicit `[Guid("...")]` attributes to both the Font and Color
  **provider** (`CVST006`) and **category** (`CVST007`).
- Link every category to its provider (`CVST008`).
- Add `[ProvideFontsAndColors(typeof(MyFontAndColorProvider))]` on the package
  class (`CVST009`).
- Call `await this.RegisterFontAndColorProvidersAsync();` inside
  `InitializeAsync` on the main thread (`CVST010`).

## Checklist

- [ ] Every `DialogPage` / `BaseOptionPage<T>` is `public` and decorated with `[ComVisible(true)]`.
- [ ] `[ProvideOptionPage]` and `[ProvideProfile]` point to the page type, not the model type.
- [ ] No secrets or tokens stored in `.vssettings` / `DialogPage`.
- [ ] Fonts/colors providers and categories have stable GUIDs and are registered in `InitializeAsync`.
