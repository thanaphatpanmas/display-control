using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

// The Presets page. The list shows one row per preset (apply, a menu to edit, move or delete it, and a chevron that shows
// its details); Add and Edit open an editor on a copy, which is saved only by its Save button. See ARCHITECTURE.md for why
// this page has one.
class PresetsPage : StackPanel
{
    const int WideEditor = 260;
    const int NarrowEditor = 160;

    // One entry of the Displays drop-down.
    class DisplayChoice
    {
        public PresetLayout Layout;
        public string MonitorId;
        public string MonitorName;
        public string Text;
        public override string ToString() { return Text; }
    }

    class ResolutionChoice
    {
        public Size Size;
        public override string ToString() { return Size.IsEmpty ? Loc.T("preset.keep") : FormatSize(Size); }
    }

    class ScaleChoice
    {
        public int Percent;
        public override string ToString() { return Percent == 0 ? Loc.T("preset.keep") : FormatScale(Percent); }
    }

    readonly MonitorService service;
    readonly Func<Keys> lightsShortcut;
    readonly HashSet<DisplayPreset> expanded = new HashSet<DisplayPreset>();
    bool isEditing;
    DisplayPreset shownActive;

    public PresetsPage(MonitorService service, Func<Keys> lightsShortcut)
    {
        this.service = service;
        this.lightsShortcut = lightsShortcut;
        Padding = new Padding(DisplayScale.Scale(32), DisplayScale.Scale(24), DisplayScale.Scale(32), DisplayScale.Scale(32));
        MaxContentWidth = 900;
        ShowList();
        service.MonitorsChanged += OnMonitorsChanged;
        service.SettingsChanged += OnSettingsChanged;
    }

    // True while the editor is open, so a refresh doesn't throw away what is being typed.
    public bool IsEditing
    {
        get { return isEditing; }
    }

    void OnMonitorsChanged()
    {
        if (!isEditing) ShowList();
    }

    // A light switched (by a preset or by hand) can make another preset the one in use.
    void OnSettingsChanged()
    {
        if (!isEditing && service.ActivePreset != shownActive) ShowLater(ShowList);
    }

    // A button that rebuilds the page is disposed by it, so the rebuild runs after its click has finished.
    void ShowLater(Action show)
    {
        BeginInvoke((Action)delegate { if (!IsDisposed) show(); });
    }

    void StartPage(string titleKey)
    {
        SuspendLayout();
        foreach (Control old in Controls.Cast<Control>().ToList()) old.Dispose();
        AutoScrollPosition = Point.Empty;
        Controls.Add(TextLabels.Title(Loc.T(titleKey)));
    }

    void ShowList()
    {
        isEditing = false;
        shownActive = service.ActivePreset;
        StartPage("preset.title");
        Controls.Add(TextLabels.Note(Loc.T("preset.hint")));
        if (service.Presets != null)
        {
            var addButton = new ThemedButton { Text = Loc.T("preset.addButton"), Glyph = Glyphs.Add, Enabled = service.Presets.Count < DisplayPreset.MaximumCount };
            addButton.Size = addButton.GetPreferredSize(Size.Empty);
            addButton.Click += delegate { ShowLater(delegate { ShowEditor(null); }); };
            Controls.Add(new SettingCard(Glyphs.Add, Loc.T("preset.add"), string.Format(Loc.T("preset.addHint"), service.Presets.Count, DisplayPreset.MaximumCount), addButton));
            if (service.Presets.Count == 0) Controls.Add(TextLabels.Note(Loc.T("preset.none")));
            foreach (DisplayPreset preset in service.Presets) AddRow(preset);
        }
        ResumeLayout(true);
    }

    // Name and arrangement; Apply, More (edit, move, delete) and the chevron on the right. A click on the row also opens it.
    void AddRow(DisplayPreset preset)
    {
        bool isOpen = expanded.Contains(preset);
        bool isActive = preset == shownActive;
        var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
        var applyButton = new ThemedButton { Text = Loc.T("preset.apply"), Glyph = Glyphs.Play, Look = isActive ? ButtonLook.Standard : ButtonLook.Accent, Margin = new Padding(0, 0, DisplayScale.Scale(4), 0) };
        applyButton.Size = applyButton.GetPreferredSize(Size.Empty);
        applyButton.Click += delegate { service.ApplyPreset(preset); };
        buttons.Controls.Add(applyButton);
        ThemedButton moreButton = AddIconButton(buttons, Glyphs.More, string.Format(Loc.T("preset.more"), preset.Name));
        moreButton.Click += delegate
        {
            ContextMenuStrip menu = CreateRowMenu(preset);
            menu.Closed += delegate { BeginInvoke((Action)menu.Dispose); };
            menu.Show(moreButton, new Point(0, moreButton.Height));
        };
        ThemedButton expandButton = AddIconButton(buttons, isOpen ? Glyphs.ChevronUp : Glyphs.ChevronDown, Loc.T(isOpen ? "preset.hideDetails" : "preset.showDetails"));
        EventHandler toggle = delegate
        {
            if (!expanded.Remove(preset)) expanded.Add(preset);
            ShowLater(ShowList);
        };
        expandButton.Click += toggle;
        buttons.Size = buttons.PreferredSize;

        string description = isActive ? Loc.T("preset.inUse") + "  ·  " + DescribeArrangement(preset) : DescribeArrangement(preset);
        var row = new SettingCard(isActive ? Glyphs.CheckMark : Glyphs.Layers, preset.Name, description, buttons) { Cursor = Theme.HandCursor, GlyphColor = isActive ? Theme.Accent : Color.Empty };
        row.Click += toggle;
        Controls.Add(row);
        if (!isOpen) return;

        var details = new DetailsTable();
        details.AddDetail("preset.displays", DescribeLayout(preset));
        details.AddDetail("preset.resolution", DescribeResolutions(preset));
        details.AddDetail("preset.scale", DescribeScales(preset));
        details.AddDetail("light.title", DescribeLight(preset.Light));
        details.AddDetail("shortcut.title", ShortcutBox.Describe(preset.Shortcut));
        Controls.Add(details.Card);
    }

    static ThemedButton AddIconButton(FlowLayoutPanel buttons, string glyph, string name)
    {
        var button = new ThemedButton { Glyph = glyph, IsIconOnly = true, Look = ButtonLook.Subtle, AccessibleName = name, Margin = new Padding(DisplayScale.Scale(4), 0, 0, 0) };
        button.Size = button.GetPreferredSize(Size.Empty);
        buttons.Controls.Add(button);
        return button;
    }

    // The row's less common commands; the first can't move up and the last can't move down.
    ContextMenuStrip CreateRowMenu(DisplayPreset preset)
    {
        int index = service.Presets.IndexOf(preset);
        ContextMenuStrip menu = ThemedMenu.Create();
        ThemedMenu.AddItem(menu.Items, Loc.T("preset.edit"), Glyphs.Edit, delegate { ShowLater(delegate { ShowEditor(preset); }); });
        ThemedMenu.AddItem(menu.Items, Loc.T("preset.moveUp"), Glyphs.ArrowUp, delegate { MovePreset(preset, -1); }).Enabled = index > 0;
        ThemedMenu.AddItem(menu.Items, Loc.T("preset.moveDown"), Glyphs.ArrowDown, delegate { MovePreset(preset, 1); }).Enabled = index < service.Presets.Count - 1;
        menu.Items.Add(new ToolStripSeparator());
        ThemedMenu.AddItem(menu.Items, Loc.T("preset.delete"), Glyphs.Delete, delegate { DeletePreset(preset); });
        return menu;
    }

    // The order is the order of the tray panel's buttons, and it is saved.
    void MovePreset(DisplayPreset preset, int step)
    {
        int index = service.Presets.IndexOf(preset);
        int target = index + step;
        if (index < 0 || target < 0 || target >= service.Presets.Count) return;
        service.Presets.RemoveAt(index);
        service.Presets.Insert(target, preset);
        service.NotifySettingsChanged();
        ShowLater(ShowList);
    }

    void DeletePreset(DisplayPreset preset)
    {
        if (MessageBox.Show(FindForm(), string.Format(Loc.T("preset.deleteConfirm"), preset.Name), AppInfo.Name, MessageBoxButtons.YesNo, MessageBoxIcon.Question, MessageBoxDefaultButton.Button2) != DialogResult.Yes) return;
        service.Presets.Remove(preset);
        expanded.Remove(preset);
        service.NotifySettingsChanged();
        ShowLater(ShowList);
    }

    // Edits a copy; Save checks it and copies it into the preset (or adds it), Cancel drops it. original is null for a new one.
    void ShowEditor(DisplayPreset original)
    {
        if (original == null && service.Presets.Count >= DisplayPreset.MaximumCount) return;
        isEditing = true;
        DisplayPreset draft = original == null ? new DisplayPreset { Name = string.Format(Loc.T("preset.newName"), service.Presets.Count + 1) } : original.Clone();
        StartPage(original == null ? "preset.newTitle" : "preset.editTitle");

        var nameBox = new TextBox { Text = draft.Name, MaxLength = DisplayPreset.MaximumNameLength, AccessibleName = Loc.T("preset.name") };
        var nameCard = new SettingCard(Glyphs.Rename, Loc.T("preset.name"), null, new InputFrame(nameBox) { Width = DisplayScale.Scale(WideEditor) });
        nameBox.TextChanged += delegate { nameCard.Description = null; };
        Controls.Add(nameCard);

        Action showResolutions = null; // set once the resolution and scale cards exist, below the Displays card
        Controls.Add(new SettingCard(Glyphs.Monitor, Loc.T("preset.displays"), Loc.T("preset.displaysHint"), CreateDisplaysBox(draft, delegate { showResolutions(); })));
        List<KeyValuePair<string, string>> displays = DisplaysOf(draft);
        Label resolutionTitle = TextLabels.Section(Loc.T("preset.resolution"));
        Label duplicateNote = TextLabels.Note(Loc.T("preset.duplicateResolution"));
        Controls.Add(resolutionTitle);
        Controls.Add(duplicateNote);
        Dictionary<string, SettingCard> resolutionCards = AddResolutionCards(draft, displays);
        Label scaleTitle = TextLabels.Section(Loc.T("preset.scale"));
        Label scaleNote = TextLabels.Note(Loc.T("preset.scaleHint"));
        Controls.Add(scaleTitle);
        Controls.Add(scaleNote);
        Dictionary<string, SettingCard> scaleCards = AddScaleCards(draft, displays);
        showResolutions = delegate
        {
            Func<string, bool> isSet = monitorId => draft.Layout == PresetLayout.Keep || draft.Layout == PresetLayout.Extend
                || (draft.Layout == PresetLayout.Only && DisplayPreset.IsSameMonitor(monitorId, draft.OnlyMonitorId));
            bool anyShown = false;
            foreach (KeyValuePair<string, SettingCard> card in resolutionCards)
            {
                bool shown = isSet(card.Key);
                card.Value.Visible = shown;
                anyShown |= shown;
            }
            duplicateNote.Visible = draft.Layout == PresetLayout.Duplicate;
            resolutionTitle.Visible = anyShown || duplicateNote.Visible;
            anyShown = false;
            foreach (KeyValuePair<string, SettingCard> card in scaleCards)
            {
                bool shown = isSet(card.Key);
                card.Value.Visible = shown;
                anyShown |= shown;
            }
            scaleTitle.Visible = scaleNote.Visible = anyShown;
            PerformLayout();
        };

        var lightBox = new ThemedComboBox { Width = DisplayScale.Scale(NarrowEditor), AccessibleName = Loc.T("light.title") };
        lightBox.Items.AddRange(new object[] { Loc.T("preset.keep"), Loc.T("common.off"), Loc.T("common.on") });
        lightBox.SelectedIndex = (int)draft.Light;
        lightBox.SelectedIndexChanged += delegate { draft.Light = (PresetLight)lightBox.SelectedIndex; };
        Controls.Add(new SettingCard(Glyphs.Power, Loc.T("light.title"), Loc.T("preset.lightHint"), lightBox));

        var shortcutBox = new ShortcutBox { Shortcut = draft.Shortcut, AccessibleName = Loc.T("shortcut.title") };
        var shortcutCard = new SettingCard(Glyphs.Keyboard, Loc.T("shortcut.title"), Loc.T("preset.shortcutHint"), new InputFrame(shortcutBox) { Width = DisplayScale.Scale(NarrowEditor) });
        shortcutBox.ShortcutChanged += delegate
        {
            draft.Shortcut = shortcutBox.Shortcut;
            shortcutCard.Description = Loc.T("preset.shortcutHint");
        };
        Controls.Add(shortcutCard);

        var bar = new FlowLayoutPanel { FlowDirection = FlowDirection.RightToLeft, WrapContents = false, BackColor = Theme.Background, Height = DisplayScale.Scale(32), Margin = new Padding(0, DisplayScale.Scale(16), 0, 0) };
        var cancelButton = new ThemedButton { Text = Loc.T("preset.cancel"), Margin = Padding.Empty };
        cancelButton.Size = cancelButton.GetPreferredSize(Size.Empty);
        cancelButton.Click += delegate { ShowLater(ShowList); };
        var saveButton = new ThemedButton { Text = Loc.T("preset.save"), Glyph = Glyphs.Save, Look = ButtonLook.Accent, Margin = new Padding(0, 0, DisplayScale.Scale(8), 0) };
        saveButton.Size = saveButton.GetPreferredSize(Size.Empty);
        saveButton.Click += delegate
        {
            draft.Name = nameBox.Text.Trim();
            string shortcutUser = ShortcutUser(original, draft.Shortcut);
            if (draft.Name.Length == 0) nameCard.ShowError(Loc.T("preset.nameEmpty"));
            if (shortcutUser != null) shortcutCard.ShowError(string.Format(Loc.T("preset.shortcutInUse"), shortcutUser));
            if (draft.Name.Length == 0 || shortcutUser != null) return;
            draft.Resolutions = draft.ResolutionsToApply(); // drops those of displays the arrangement leaves off
            if (original == null) service.Presets.Add(draft);
            else original.CopyFrom(draft);
            service.NotifySettingsChanged();
            ShowLater(ShowList);
        };
        bar.Controls.Add(cancelButton);
        bar.Controls.Add(saveButton);
        Controls.Add(bar);
        // A child whose window is first made when it is shown goes to the top of the page, so all are made before any hides.
        foreach (Control child in Controls) child.Handle.ToString();
        showResolutions();
        ResumeLayout(true);
        nameBox.Focus();
    }

    // Leave as is, Extend, Duplicate, then "Only" each connected display, and the preset's own display if it is not here.
    ThemedComboBox CreateDisplaysBox(DisplayPreset draft, Action showResolutions)
    {
        var choices = new List<DisplayChoice>
        {
            new DisplayChoice { Layout = PresetLayout.Keep, Text = Loc.T("preset.keep") },
            new DisplayChoice { Layout = PresetLayout.Extend, Text = Loc.T("preset.extend") },
            new DisplayChoice { Layout = PresetLayout.Duplicate, Text = Loc.T("preset.duplicate") }
        };
        foreach (MonitorInfo monitor in service.Monitors)
            choices.Add(new DisplayChoice { Layout = PresetLayout.Only, MonitorId = monitor.Id, MonitorName = monitor.Name, Text = string.Format(Loc.T("preset.only"), monitor.Name) });
        if (draft.Layout == PresetLayout.Only && choices.All(c => !DisplayPreset.IsSameMonitor(c.MonitorId, draft.OnlyMonitorId)))
            choices.Add(new DisplayChoice { Layout = PresetLayout.Only, MonitorId = draft.OnlyMonitorId, MonitorName = draft.OnlyMonitorName, Text = DescribeLayout(draft) });

        var box = new ThemedComboBox { Width = DisplayScale.Scale(WideEditor), AccessibleName = Loc.T("preset.displays") };
        box.Items.AddRange(choices.ToArray());
        box.SelectedItem = choices.First(c => c.Layout == draft.Layout && (c.Layout != PresetLayout.Only || DisplayPreset.IsSameMonitor(c.MonitorId, draft.OnlyMonitorId)));
        box.SelectedIndexChanged += delegate
        {
            var choice = (DisplayChoice)box.SelectedItem;
            draft.Layout = choice.Layout;
            draft.OnlyMonitorId = choice.MonitorId;
            draft.OnlyMonitorName = choice.MonitorName;
            showResolutions();
        };
        return box;
    }

    // The displays a preset can set, by id and name: those that are on, those the preset has a resolution or scale for, and
    // the display of an "only" preset.
    List<KeyValuePair<string, string>> DisplaysOf(DisplayPreset draft)
    {
        var names = new List<KeyValuePair<string, string>>();
        foreach (MonitorInfo monitor in service.Monitors) names.Add(new KeyValuePair<string, string>(monitor.Id, monitor.Name));
        foreach (PresetResolution saved in draft.Resolutions) names.Add(new KeyValuePair<string, string>(saved.MonitorId, saved.MonitorName));
        if (draft.Layout == PresetLayout.Only) names.Add(new KeyValuePair<string, string>(draft.OnlyMonitorId, draft.OnlyMonitorName));
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return names.Where(n => n.Key != null && seen.Add(n.Key)).Select(n => new KeyValuePair<string, string>(n.Key, n.Value ?? n.Key)).ToList();
    }

    // One card per display. A display that is on offers its own resolutions, and a saved one it doesn't offer is dropped; a
    // display that isn't on offers only its saved one. Choices stay in the draft while the arrangement changes; Save keeps
    // those that apply.
    Dictionary<string, SettingCard> AddResolutionCards(DisplayPreset draft, List<KeyValuePair<string, string>> displays)
    {
        var cards = new Dictionary<string, SettingCard>(StringComparer.OrdinalIgnoreCase);
        foreach (KeyValuePair<string, string> display in displays)
        {
            string monitorId = display.Key;
            string monitorName = display.Value;
            MonitorInfo monitor = service.Monitors.FirstOrDefault(m => DisplayPreset.IsSameMonitor(m.Id, monitorId));
            PresetResolution saved = draft.ResolutionOf(monitorId);
            if (monitor != null && (monitor.Resolutions == null || monitor.Resolutions.Count == 0) && (saved == null || !saved.HasSize)) continue; // nothing to choose
            Size savedSize = saved == null || !saved.HasSize ? Size.Empty : new Size(saved.Width, saved.Height);
            var sizes = new List<Size> { Size.Empty };
            if (monitor != null && monitor.Resolutions != null) sizes.AddRange(monitor.Resolutions);
            if (!sizes.Contains(savedSize))
            {
                if (monitor != null && monitor.Resolutions != null) draft.SetResolution(monitorId, monitorName, Size.Empty);
                else sizes.Add(savedSize);
            }

            var box = new ThemedComboBox { Width = DisplayScale.Scale(NarrowEditor), AccessibleName = string.Format(Loc.T("preset.resolutionOf"), monitorName) };
            box.Items.AddRange(sizes.Select(size => (object)new ResolutionChoice { Size = size }).ToArray());
            box.SelectedIndex = Math.Max(0, sizes.IndexOf(savedSize));
            box.SelectedIndexChanged += delegate { draft.SetResolution(monitorId, monitorName, ((ResolutionChoice)box.SelectedItem).Size); };
            var card = new SettingCard(Glyphs.Monitor, monitorName, monitor == null ? Loc.T("preset.notOn") : null, box);
            Controls.Add(card);
            cards.Add(monitorId, card);
        }
        return cards;
    }

    // One card per display, offering every scale Windows has; which of them a display takes depends on its resolution, and
    // Windows refuses the others when the preset is applied.
    Dictionary<string, SettingCard> AddScaleCards(DisplayPreset draft, List<KeyValuePair<string, string>> displays)
    {
        var cards = new Dictionary<string, SettingCard>(StringComparer.OrdinalIgnoreCase);
        var percents = new List<int> { 0 };
        percents.AddRange(DisplayPreset.ScalePercents);
        foreach (KeyValuePair<string, string> display in displays)
        {
            string monitorId = display.Key;
            string monitorName = display.Value;
            MonitorInfo monitor = service.Monitors.FirstOrDefault(m => DisplayPreset.IsSameMonitor(m.Id, monitorId));
            PresetResolution saved = draft.ResolutionOf(monitorId);
            var box = new ThemedComboBox { Width = DisplayScale.Scale(NarrowEditor), AccessibleName = string.Format(Loc.T("preset.scaleOf"), monitorName) };
            box.Items.AddRange(percents.Select(percent => (object)new ScaleChoice { Percent = percent }).ToArray());
            box.SelectedIndex = Math.Max(0, percents.IndexOf(saved == null ? 0 : saved.ScalePercent));
            box.SelectedIndexChanged += delegate { draft.SetScale(monitorId, monitorName, ((ScaleChoice)box.SelectedItem).Percent); };
            var card = new SettingCard(Glyphs.Monitor, monitorName, monitor == null ? Loc.T("preset.notOn") : string.Format(Loc.T("preset.scaleNow"), FormatScale(monitor.ScalePercent)), box);
            Controls.Add(card);
            cards.Add(monitorId, card);
        }
        return cards;
    }

    // Who else uses a shortcut: another preset or the lights. original is the preset being edited (null for a new one).
    string ShortcutUser(DisplayPreset original, Keys shortcut)
    {
        if (shortcut == Keys.None) return null;
        if (shortcut == lightsShortcut()) return Loc.T("shortcut.lights");
        DisplayPreset other = service.Presets.FirstOrDefault(p => p != original && p.Shortcut == shortcut);
        return other == null ? null : other.Name;
    }

    // "Only Studio Display 27 · 1920 × 1080 · Light off"; parts left as they are are not named.
    static string DescribeArrangement(DisplayPreset preset)
    {
        var parts = new List<string>();
        if (preset.Layout != PresetLayout.Keep) parts.Add(DescribeLayout(preset));
        List<PresetResolution> resolutions = preset.ResolutionsToApply();
        if (resolutions.Count == 1)
        {
            if (resolutions[0].HasSize) parts.Add(DescribeResolutions(preset));
            if (resolutions[0].ScalePercent > 0) parts.Add(DescribeScales(preset));
        }
        else if (resolutions.Count > 1) parts.Add(string.Format(Loc.T("preset.resolutionCount"), resolutions.Count));
        if (preset.Light != PresetLight.Keep) parts.Add(Loc.T(preset.Light == PresetLight.Off ? "preset.lightOff" : "preset.lightOn"));
        return parts.Count == 0 ? Loc.T("preset.changesNothing") : string.Join("  ·  ", parts.ToArray());
    }

    static string DescribeLayout(DisplayPreset preset)
    {
        switch (preset.Layout)
        {
            case PresetLayout.Extend: return Loc.T("preset.extend");
            case PresetLayout.Duplicate: return Loc.T("preset.duplicate");
            case PresetLayout.Only: return string.Format(Loc.T("preset.only"), preset.OnlyMonitorName ?? preset.OnlyMonitorId);
            default: return Loc.T("preset.keep");
        }
    }

    // "1920 × 1080" for an "only" preset; otherwise each display by name: "LG ULTRAFINE 2560 × 1440  ·  ARZOPA 1920 × 1080".
    static string DescribeResolutions(DisplayPreset preset)
    {
        return DescribeEach(preset, r => r.HasSize ? FormatSize(new Size(r.Width, r.Height)) : null);
    }

    // "300%" for an "only" preset; otherwise each display by name, as the resolutions.
    static string DescribeScales(DisplayPreset preset)
    {
        return DescribeEach(preset, r => r.ScalePercent > 0 ? FormatScale(r.ScalePercent) : null);
    }

    // valueOf gives null for a display whose value is left as is.
    static string DescribeEach(DisplayPreset preset, Func<PresetResolution, string> valueOf)
    {
        string[] parts = preset.ResolutionsToApply().Where(r => valueOf(r) != null)
            .Select(r => (preset.Layout == PresetLayout.Only ? string.Empty : (r.MonitorName ?? r.MonitorId) + " ") + valueOf(r)).ToArray();
        return parts.Length == 0 ? Loc.T("preset.keep") : string.Join("  ·  ", parts);
    }

    static string DescribeLight(PresetLight light)
    {
        return light == PresetLight.Keep ? Loc.T("preset.keep") : Loc.T(light == PresetLight.Off ? "common.off" : "common.on");
    }

    static string FormatSize(Size size)
    {
        return size.Width + " × " + size.Height;
    }

    static string FormatScale(int percent)
    {
        return percent + "%";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            service.MonitorsChanged -= OnMonitorsChanged;
            service.SettingsChanged -= OnSettingsChanged;
        }
        base.Dispose(disposing);
    }
}
