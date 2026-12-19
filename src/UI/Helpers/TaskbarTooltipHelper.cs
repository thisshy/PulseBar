namespace LiteMonitor.src.UI.Helpers;

public sealed class TaskbarTooltipHelper : IDisposable
{
    private readonly Form _targetForm;
    private readonly Settings _cfg;
    private readonly Func<MetricItem[]> _readItems;
    private readonly Func<LiteTooltipForm> _createPopup;
    private LiteTooltipForm? _tooltipForm;
    private readonly System.Windows.Forms.Timer _delay = new() { Interval=400 };
    private readonly System.Windows.Forms.Timer _poll = new() { Interval=500 };
    private bool _hovering, _ready, _disposed;

    public TaskbarTooltipHelper(Form target, Settings cfg, UIController ui)
        : this(target,cfg,()=>ui.HoverItems) { }

    internal TaskbarTooltipHelper(Form target, Settings cfg, Func<MetricItem[]> readItems, Func<LiteTooltipForm>? createPopup=null)
    {
        _targetForm=target;
        _cfg=cfg;
        _readItems=readItems;
        _createPopup=createPopup ?? (()=>new LiteTooltipForm());
        _delay.Tick+=OnDelay;
        _poll.Tick+=OnPoll;
        ReloadMode();
    }

    private bool Enabled => !_disposed && !_targetForm.IsDisposed && !_targetForm.Disposing &&
        _cfg.TaskbarHoverShowAll && _cfg.HoverKeys.Length>0;

    private void Detach()
    {
        _poll.Stop();
        _delay.Stop();
        _targetForm.MouseEnter-=Enter;
        _targetForm.MouseLeave-=Leave;
        _targetForm.MouseMove-=Move;
        _ready=_hovering=false;
        Hide();
    }

    public void ReloadMode()
    {
        if (_disposed) return;
        Detach();
        if (!Enabled)
        {
            _tooltipForm?.Dispose();
            _tooltipForm=null;
            return;
        }
        if (_cfg.TaskbarClickThrough) _poll.Start();
        else
        {
            _targetForm.MouseEnter+=Enter;
            _targetForm.MouseLeave+=Leave;
            _targetForm.MouseMove+=Move;
        }
    }

    private void OnPoll(object? sender, EventArgs e)
    {
        if (!Enabled || !_targetForm.IsHandleCreated) return;
        bool inside=_targetForm.RectangleToScreen(_targetForm.ClientRectangle).Contains(Cursor.Position);
        if (inside && !_hovering) Enter(sender,e);
        else if (!inside && _hovering) Leave(sender,e);
    }

    private void Enter(object? sender, EventArgs e)
    {
        if (!Enabled) return;
        _hovering=true;
        _ready=false;
        _delay.Stop();
        _delay.Start();
    }

    private void Move(object? sender, MouseEventArgs e)
    {
        if (_hovering && !_ready) Enter(sender,e);
    }

    private void Leave(object? sender, EventArgs e)
    {
        if (_disposed) return;
        _hovering=_ready=false;
        _delay.Stop();
        Hide();
    }

    private void Hide()
    {
        if (_tooltipForm is { IsDisposed:false, Disposing:false, Visible:true } popup) popup.Hide();
    }

    private void OnDelay(object? sender, EventArgs e)
    {
        if (_disposed) return;
        _delay.Stop();
        if (!_hovering || !Enabled) return;
        _ready=true;
        UpdateContent();
    }

    public void UpdateContent()
    {
        if (!Enabled || !_hovering || !_ready || !_targetForm.IsHandleCreated ||
            _targetForm is TaskbarForm { IsMenuOpen:true })
        {
            Hide();
            return;
        }
        var items=_readItems();
        if (items.Length==0) { Hide(); return; }

        // Windows can close an owned popup independently of the taskbar panel.
        // Recreate it on demand and never call Show on an already disposed form.
        if (_tooltipForm is { Disposing:true }) return;
        if (_tooltipForm==null || _tooltipForm.IsDisposed) _tooltipForm=_createPopup();
        var popup=_tooltipForm;
        var bounds=_targetForm.RectangleToScreen(_targetForm.ClientRectangle);
        popup.SetData(items,_cfg,_targetForm.DeviceDpi,bounds,Cursor.Position);
        if (Enabled && _hovering && _ready && !popup.Visible && !popup.IsDisposed && !popup.Disposing)
            popup.Show(_targetForm);
    }

    public void Dispose()
    {
        if (_disposed) return;
        _disposed=true;
        Detach();
        _delay.Dispose();
        _poll.Dispose();
        _tooltipForm?.Dispose();
        _tooltipForm=null;
    }
}
