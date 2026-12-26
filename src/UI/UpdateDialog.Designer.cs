using LiteMonitor.src.UI;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor;

partial class UpdateDialog
{
    private readonly Label lblVersion=new(),lblStatus=new(),label1=new();
    private readonly RichTextBox rtbChangelog=new();
    private readonly TransferMeter progress=new();
    private readonly SurfaceButton btnUpdate=new(){Primary=true},btnCancel=new();

    private void InitializeComponent()
    {
        SuspendLayout();
        AutoScaleMode=AutoScaleMode.Dpi;
        AutoScaleDimensions=new SizeF(96,96);
        ClientSize=new Size(456,342);
        FormBorderStyle=FormBorderStyle.FixedDialog;
        MaximizeBox=MinimizeBox=false;
        StartPosition=FormStartPosition.CenterScreen;
        DoubleBuffered=true;
        BackColor=Surface;
        ForeColor=Title;
        Icon=Properties.Resources.AppIcon;
        Font=new Font("Microsoft YaHei UI",9.5f);
        HandleCreated+=(_,_)=>HistoryStyle.Caption(this);
        label1.Bounds=new(71,17,362,29);
        label1.Font=new Font(Font.FontFamily,13f,FontStyle.Bold);
        label1.AutoEllipsis=true;
        lblVersion.Bounds=new(72,48,358,22);
        lblVersion.ForeColor=Ice;
        lblVersion.AutoEllipsis=true;
        rtbChangelog.Bounds=new(24,88,408,123);
        rtbChangelog.BackColor=Sheet;
        rtbChangelog.ForeColor=Title;
        rtbChangelog.BorderStyle=BorderStyle.None;
        rtbChangelog.ReadOnly=true;
        rtbChangelog.TabIndex=2;
        lblStatus.Bounds=new(23,229,410,23);
        lblStatus.ForeColor=Muted;
        lblStatus.AutoEllipsis=true;
        progress.Bounds=new(24,258,408,6);
        btnUpdate.Bounds=new(319,285,114,36);
        btnUpdate.TabIndex=0;
        btnUpdate.Click+=btnUpdate_Click;
        btnCancel.Bounds=new(214,285,96,36);
        btnCancel.TabIndex=1;
        btnCancel.Click+=btnCancel_Click;
        AcceptButton=btnUpdate;
        Controls.AddRange([label1,lblVersion,rtbChangelog,lblStatus,progress,btnCancel,btnUpdate]);
        ResumeLayout(true);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Prepare(e.Graphics,ClientSize,456,342);
        Brand(e.Graphics,21,21,40);
        Box(e.Graphics,new(18,77,420,144),10,Sheet,Edge);
    }

    private sealed class TransferMeter : Control
    {
        private readonly System.Windows.Forms.Timer _timer=new() {Interval=32};
        private int _percent;
        private ProgressBarStyle _style;
        internal TransferMeter()
        {
            DoubleBuffered=true;
            TabStop=false;
            BackColor=Surface;
            _timer.Tick+=(_,_)=>Invalidate();
        }
        internal ProgressBarStyle Style
        {
            get=>_style;
            set{ _style=value; _timer.Enabled=Motion.Allowed && value==ProgressBarStyle.Marquee; Invalidate(); }
        }
        internal int Value { get=>_percent; set{_percent=Math.Clamp(value,0,100);Invalidate();} }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g=e.Graphics;
            g.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            Box(g,ClientRectangle,Height/2f,Raised);
            float w=Width*_percent/100f,x=0;
            if(_style==ProgressBarStyle.Marquee)
            {
                w=Width*.31f;
                x=_timer.Enabled?(Width-w)*(.5f-.5f*MathF.Cos(Environment.TickCount64%1500*MathF.PI/750)) : 0;
            }
            if (w>0) Box(g,new(x,0,w,Height),Height/2f,Ice);
        }
        protected override void Dispose(bool disposing)
        {
            if(disposing) _timer?.Dispose();
            base.Dispose(disposing);
        }
    }
}
