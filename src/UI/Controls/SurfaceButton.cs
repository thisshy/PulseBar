using System.Drawing.Drawing2D;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI;

// A short, local transition. No timer runs while the pointer is still.
internal class SurfaceButton : Button
{
    private System.Windows.Forms.Timer? _motion;
    private long _started;
    private float _from, _to;
    private bool _pressed;
    protected bool Hot { get; private set; }
    protected float Heat { get; private set; }
    public bool Active { get; set; }
    public bool Primary { get; init; }
    internal SurfaceButton()
    {
        FlatStyle=FlatStyle.Flat;
        FlatAppearance.BorderSize=0;
        SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer,true);
        BackColor=Surface;
        Cursor=Cursors.Hand;
    }

    private void Aim()
    {
        float target=_pressed ? 1 : Hot ? .64f : 0;
        if (_to==target) return;
        _to=target;
        if (!IsHandleCreated || !Visible || !Motion.Allowed)
        {
            _motion?.Stop();
            Heat=target;
            Invalidate();
            return;
        }
        if (_motion==null)
        {
            _motion=new() { Interval=16 };
            _motion.Tick+=Advance;
        }
        _started=Environment.TickCount64;
        _from=Heat;
        _motion.Start();
    }

    private void Advance(object? sender,EventArgs e)
    {
        float t=Math.Clamp((Environment.TickCount64-_started)/105f,0,1);
        Heat=_from+(_to-_from)*(1-(1-t)*(1-t)*(1-t));
        if (t>=1) _motion!.Stop();
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); Hot=true; Aim(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); Hot=false; _pressed=false; Aim(); }
    protected override void OnMouseDown(MouseEventArgs e) { base.OnMouseDown(e); _pressed=e.Button==MouseButtons.Left; Aim(); }
    protected override void OnMouseCaptureChanged(EventArgs e)
    {
        base.OnMouseCaptureChanged(e);
        if (!Capture && _pressed) { _pressed=false; Aim(); }
    }
    protected override void OnVisibleChanged(EventArgs e)
    {
        if (!Visible) { Hot=_pressed=false; Heat=_to=0; _motion?.Stop(); }
        base.OnVisibleChanged(e);
    }
    protected override void Dispose(bool disposing)
    {
        if (disposing) { _motion?.Dispose(); _motion=null; }
        base.Dispose(disposing);
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g=e.Graphics;
        g.Clear(BackColor);
        float scale=DeviceDpi/96f;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        Color fill=Primary && Enabled ? Ice : Active ? Selected : Sheet;
        Box(g,new(1,1,Width-2,Height-2),scale*8,Mix(fill,Primary ? Surface : Title,Heat*.11f),
            Focused && ShowFocusCues ? Ice : Active ? Color.FromArgb(120,Ice) : SoftLine);
        var ink=!Enabled ? Muted : Primary ? Surface : Active || Hot ? Title : Muted;
        TextRenderer.DrawText(g,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|
            TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix);
    }
}
