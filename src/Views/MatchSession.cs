using System.Collections.Generic;
using System.Linq;

// One test-pattern window per controllable monitor, all showing the same pattern. Any of them can switch the pattern,
// hide the controls, save a match point or close the whole session.
class MatchSession
{
    static MatchSession current;

    readonly MonitorService service;
    readonly List<MatchPatternForm> forms = new List<MatchPatternForm>();
    readonly HashSet<string> monitorIds;
    bool closing;

    public static void Start(MonitorService service)
    {
        if (current != null)
        {
            current.forms[0].Activate();
            return;
        }
        List<MonitorInfo> monitors = service.Monitors.Where(m => m.Backend != MonitorBackend.None).ToList();
        if (monitors.Count == 0) return;
        current = new MatchSession(service, monitors);
    }

    MatchSession(MonitorService service, List<MonitorInfo> monitors)
    {
        this.service = service;
        monitorIds = new HashSet<string>(monitors.Select(m => m.Id));
        foreach (MonitorInfo monitor in monitors)
        {
            var form = new MatchPatternForm(service, monitor);
            form.PatternRequested += pattern => { foreach (MatchPatternForm each in forms) each.ShowPattern(pattern); };
            form.ToggleControlsRequested += delegate
            {
                bool visible = !forms[0].ControlsVisible;
                foreach (MatchPatternForm each in forms) each.ControlsVisible = visible;
            };
            form.SaveRequested += Save;
            form.CloseRequested += Close;
            form.FormClosed += delegate { Close(); }; // Alt+F4 on one window closes them all
            forms.Add(form);
        }
        service.MonitorsChanged += OnMonitorsChanged;
        foreach (MatchPatternForm form in forms) form.Show();
        forms[0].Activate();
    }

    void Save(MonitorFeature feature)
    {
        int count = service.SaveMatchPoint(feature);
        string featureName = Loc.T("feature." + feature);
        string status = count > 0 ? string.Format(Loc.T("pattern.saved"), featureName, count) : string.Format(Loc.T("sync.needsTwo"), featureName);
        foreach (MatchPatternForm form in forms) form.ShowStatus(status);
    }

    // A monitor that disappears takes its controls with it, so the session ends when the set of monitors changes.
    void OnMonitorsChanged()
    {
        var ids = new HashSet<string>(service.Monitors.Where(m => m.Backend != MonitorBackend.None).Select(m => m.Id));
        if (!ids.SetEquals(monitorIds)) Close();
    }

    void Close()
    {
        if (closing) return;
        closing = true;
        service.MonitorsChanged -= OnMonitorsChanged;
        foreach (MatchPatternForm form in forms)
        {
            if (!form.IsDisposed) form.Close();
            form.Dispose();
        }
        current = null;
    }
}
