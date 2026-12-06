using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

// The Settings page of the app window. Like Windows Settings, every change is applied at once; there is no OK button.
class SettingsPage : StackPanel
{
    const int NarrowEditor = 160;
    const int WideEditor = 260;

    readonly AppSettings working;
    readonly Action<AppSettings> apply;
    readonly Func<bool, bool> setRunAsAdministrator;
    readonly ThemedComboBox languageBox = new ThemedComboBox();
    readonly ThemedComboBox themeBox = new ThemedComboBox();
    readonly ThemedComboBox leftClickBox = new ThemedComboBox { FitDropDownWidth = true };
    readonly ToggleSwitch startupSwitch = new ToggleSwitch();
    readonly ToggleSwitch adminSwitch = new ToggleSwitch();
    bool isLoading;

    public SettingsPage(AppSettings current, Action<AppSettings> apply, Func<bool, bool> setRunAsAdministrator, Action checkForUpdates)
    {
        working = current.Clone();
        this.apply = apply;
        this.setRunAsAdministrator = setRunAsAdministrator;
        Padding = new Padding(DisplayScale.Scale(32), DisplayScale.Scale(24), DisplayScale.Scale(32), DisplayScale.Scale(32));
        MaxContentWidth = 900;

        isLoading = true;
        Controls.Add(TextLabels.Title(Loc.T("settings.title")));
        AddGeneralSection();
        AddShortcutSection();
        AddAboutSection(checkForUpdates);
        isLoading = false;
    }

    void AddGeneralSection()
    {
        Controls.Add(TextLabels.Section(Loc.T("settings.general")));

        languageBox.Items.AddRange(new object[] { "English", "ไทย" });
        languageBox.Width = DisplayScale.Scale(NarrowEditor);
        languageBox.SelectedIndex = working.Language == "th" ? 1 : 0;
        languageBox.SelectedIndexChanged += delegate
        {
            if (isLoading) return;
            working.Language = languageBox.SelectedIndex == 1 ? "th" : "en";
            apply(working.Clone());
        };
        AddCard(Glyphs.Globe, "settings.language", null, languageBox);

        themeBox.Items.AddRange(new object[] { Loc.T("settings.themeSystem"), Loc.T("settings.themeLight"), Loc.T("settings.themeDark") });
        themeBox.Width = DisplayScale.Scale(NarrowEditor);
        themeBox.SelectedIndex = (int)working.Theme;
        themeBox.SelectedIndexChanged += delegate
        {
            if (isLoading) return;
            working.Theme = (ThemeChoice)themeBox.SelectedIndex;
            apply(working.Clone());
        };
        AddCard(Glyphs.Palette, "settings.theme", Loc.T("settings.themeHint"), themeBox);

        // Same order as LeftClickAction.
        leftClickBox.Items.AddRange(new object[] { Loc.T("settings.leftClickDialog"), Loc.T("settings.leftClickMenu") });
        leftClickBox.Width = DisplayScale.Scale(WideEditor);
        leftClickBox.SelectedIndex = (int)working.LeftClick;
        leftClickBox.SelectedIndexChanged += delegate
        {
            if (isLoading) return;
            working.LeftClick = (LeftClickAction)leftClickBox.SelectedIndex;
            apply(working.Clone());
        };
        AddCard(Glyphs.Mouse, "settings.leftClick", Loc.T("settings.leftClickHint"), leftClickBox);

        startupSwitch.Checked = StartupRegistration.IsEnabled;
        SettingCard startupCard = AddCard(Glyphs.Power, "settings.startup", Loc.T("settings.startupHint"), startupSwitch);
        startupSwitch.CheckedChanged += delegate
        {
            if (isLoading) return;
            try
            {
                StartupRegistration.SetEnabled(startupSwitch.Checked);
                startupCard.Description = Loc.T("settings.startupHint");
            }
            catch (UnauthorizedAccessException error)
            {
                startupCard.ShowError(string.Format(Loc.T("settings.startupError"), error.Message));
            }
        };

        adminSwitch.Checked = working.RunAsAdministrator;
        adminSwitch.AccessibleName = Loc.T("settings.runAsAdmin");
        AddCard(Glyphs.Shield, "settings.runAsAdmin", Loc.T("settings.runAsAdminHint"), adminSwitch);
        adminSwitch.CheckedChanged += delegate
        {
            if (isLoading) return;
            working.RunAsAdministrator = setRunAsAdministrator(adminSwitch.Checked);
            if (working.RunAsAdministrator == adminSwitch.Checked) return;
            isLoading = true;
            adminSwitch.Checked = working.RunAsAdministrator;
            isLoading = false;
        };
    }

    void AddShortcutSection()
    {
        Controls.Add(TextLabels.Section(Loc.T("shortcut.title")));
        var box = new ShortcutBox { Shortcut = working.LightsShortcut, AccessibleName = Loc.T("shortcut.lights") };
        var resetButton = new ThemedButton { Text = Loc.T("shortcut.useDefault"), Margin = new Padding(DisplayScale.Scale(8), 0, 0, 0) };
        resetButton.Size = resetButton.GetPreferredSize(Size.Empty);
        resetButton.Enabled = working.LightsShortcut != AppSettings.DefaultLightsShortcut;
        Action save = delegate
        {
            working.LightsShortcut = box.Shortcut;
            resetButton.Enabled = box.Shortcut != AppSettings.DefaultLightsShortcut;
            apply(working.Clone());
        };
        box.ShortcutChanged += delegate { save(); };
        resetButton.Click += delegate
        {
            box.Shortcut = AppSettings.DefaultLightsShortcut;
            save();
        };

        var editor = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        editor.Controls.Add(new InputFrame(box) { Width = DisplayScale.Scale(NarrowEditor), Margin = Padding.Empty });
        editor.Controls.Add(resetButton);
        editor.Size = editor.PreferredSize;
        AddCard(Glyphs.Keyboard, "shortcut.lights", Loc.T("shortcut.lightsHint"), editor);
    }

    void AddAboutSection(Action checkForUpdates)
    {
        Controls.Add(TextLabels.Section(Loc.T("settings.about")));
        var updateButton = new ThemedButton { Text = Loc.T("menu.checkUpdates"), Glyph = Glyphs.Sync };
        updateButton.Size = updateButton.GetPreferredSize(Size.Empty);
        updateButton.Click += delegate { checkForUpdates(); };
        Controls.Add(new SettingCard(Glyphs.Info, AppInfo.Name + " " + AppInfo.Version, Loc.T("settings.aboutDescription"), updateButton));

        var siteButton = new ThemedButton { Text = Loc.T("settings.openWebsite"), Glyph = Glyphs.OpenExternal };
        siteButton.Size = siteButton.GetPreferredSize(Size.Empty);
        siteButton.Click += delegate { Process.Start(new ProcessStartInfo(AppInfo.RepositoryUrl) { UseShellExecute = true }); };
        Controls.Add(new SettingCard(Glyphs.Globe, Loc.T("settings.website"), AppInfo.RepositoryUrl, siteButton));
    }

    SettingCard AddCard(string glyph, string titleKey, string description, Control editor)
    {
        var card = new SettingCard(glyph, Loc.T(titleKey), description, editor);
        Controls.Add(card);
        return card;
    }
}
