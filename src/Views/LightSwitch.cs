// On/off switch for one monitor's light: off sets its brightness to 0, on puts the previous brightness back.
// It follows changes made elsewhere (the shortcut, the other windows, or raising the brightness by hand).
class LightSwitch : ToggleSwitch
{
    readonly MonitorService service;
    readonly string monitorId;
    bool isShowingState;

    public LightSwitch(MonitorService service, MonitorInfo monitor)
    {
        this.service = service;
        monitorId = monitor.Id;
        AccessibleName = string.Format(Loc.T("light.named"), monitor.Name);
        ShowState();
        service.SettingsChanged += ShowState;
    }

    protected override void OnCheckedChanged(System.EventArgs e)
    {
        base.OnCheckedChanged(e);
        if (isShowingState) return;
        service.SetLight(monitorId, Checked);
    }

    void ShowState()
    {
        isShowingState = true;
        Checked = service.IsLightOn(monitorId);
        isShowingState = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) service.SettingsChanged -= ShowState;
        base.Dispose(disposing);
    }
}
