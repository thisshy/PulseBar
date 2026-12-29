using System.Drawing.Drawing2D;
using static LiteMonitor.src.UI.PanelArt;
namespace LiteMonitor.src.UI;

public sealed partial class SettingsForm
{
    private int _sourceRequest;
    private Mirror? _mirror;

    private void MarkChanged()
    {
        _edited=true;
        if (_savedNotice.Enabled) _savedNotice.Stop();
        _save?.Invalidate();
    }

    private void SwitchTheme()
    {
        EndMirror();
        Bitmap? previous=null;
        if (Visible && Motion.Allowed)
        {
            previous=new Bitmap(Width,Height);
            DrawToBitmap(previous,ClientRectangle);
        }
        _draft.LightAppearance=!_draft.LightAppearance;
        ApplyTheme(_draft.LightAppearance);
        MarkChanged();
        BackColor=Surface;
        if (_search!=null) { _search.BackColor=Bar; _search.ForeColor=Title; }
        foreach(Control c in Controls) if(c is Face) c.BackColor=Surface;
        Invalidate(true);
        if (previous==null) return;
        _mirror=new Mirror(previous,EndMirror) { Bounds=ClientRectangle };
        Controls.Add(_mirror);
        _mirror.BringToFront();
        _mirror.Play();
    }

    private void ApplyTheme(bool light)
    {
        if (Light==light) return;
        Light=light;
        foreach (var form in Application.OpenForms.Cast<Form>().ToArray())
        {
            if (form.IsDisposed || form.Disposing || form==this) continue;
            if (form is HardwareTrendForm trend) trend.RefreshPalette();
            if (form is TrafficHistoryForm traffic) traffic.RefreshPalette();
            form.Invalidate(true);
        }
    }

    private void EndMirror()
    {
        var old=_mirror;
        _mirror=null;
        old?.Dispose();
    }

    // Paint just the outgoing frame. Two mirrored leaves uncover the real controls.
    private sealed class Mirror : Control
    {
        private readonly Bitmap _old;
        private readonly Motion _transition;
        internal Mirror(Bitmap old,Action done)
        {
            _old=old;
            TabStop=false;
            DoubleBuffered=true;
            _transition=new Motion(()=>{
                if (!_transition!.Running) { done(); return; }
                float w=Width*.5f*(1-_transition.Ease);
                using var cut=new Region(new RectangleF(0,0,w,Height));
                cut.Union(new RectangleF(Width-w,0,w,Height));
                Region=cut.Clone();
                Invalidate();
            });
        }
        internal void Play()=>_transition.Start(315);
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            float w=Width*.5f*(1-_transition.Ease);
            g.DrawImageUnscaled(_old,0,0);
            for (int side=0;side<2;side++)
            {
                var state=g.Save();
                if(side==1){g.TranslateTransform(Width,0);g.ScaleTransform(-1,1);}
                using var shade=new LinearGradientBrush(new PointF(w-43,0),new PointF(w+1,0),
                    Color.FromArgb(0,Ice),Color.FromArgb(120,Ice));
                g.FillRectangle(shade,w-42,0,42,Height);
                using var edge=new Pen(Color.FromArgb(195,Mint),2);
                g.DrawLine(edge,w-1,0,w-1,Height);
                g.Restore(state);
            }
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing){_transition.Dispose();_old.Dispose();}
            base.Dispose(disposing);
        }
    }

    private bool MoveFocus(Face from,Keys keys)
    {
        if (!Picking && _tab!=4) return false;
        var cells=Picking ? _results : _cards;
        int now=cells.IndexOf(from);
        if (now<0) return false;
        int n=Picking ? _matches.Count : Ordered.Count;
        var direction=keys & Keys.KeyCode;
        bool swapping=_tab==4 && (keys & Keys.Modifiers)==Keys.Alt;
        if (!swapping && (keys&Keys.Modifiers)!=0) return false;
        bool pairs=!Picking && !_orderHover;
        int x=pairs ? (now/2)%4 : now%4;
        int y=pairs ? 2*(now/8)+now%2 : now/4;
        switch(direction)
        {
            case Keys.Left: x--; break;
            case Keys.Right: x++; break;
            case Keys.Up: y--; break;
            case Keys.Down: y++; break;
            default: return false;
        }
        if (x<0 || x>3 || y<0) return true;
        int next=pairs ? (y/2)*8+x*2+y%2 : y*4+x;
        if (next>=n) return true;
        if (swapping)
        {
            string moving=Ordered[now];
            Swap(now,next);
            next=Ordered.IndexOf(moving);
        }
        cells[next].Focus();
        return true;
    }
}
