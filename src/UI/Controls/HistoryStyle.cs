using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using static LiteMonitor.src.UI.PanelArt;

namespace LiteMonitor.src.UI;

internal static class HistoryStyle
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
    internal static void Caption(Form f)
    {
        if(!f.IsHandleCreated || !OperatingSystem.IsWindowsVersionAtLeast(10,0,19041)) return;
        int dark=Light ? 0 : 1;
        DwmSetWindowAttribute(f.Handle,20,ref dark,sizeof(int));
    }

    internal static void Window(Form f,string label,int width,int height)
    {
        f.AutoScaleMode=AutoScaleMode.None;
        f.Text="PulseBar   ·   "+label;
        f.Icon=Properties.Resources.AppIcon;
        f.BackColor=Surface;
        f.ForeColor=Title;
        f.Font=new Font("Microsoft YaHei UI",9f);
        f.StartPosition=FormStartPosition.CenterScreen;
        f.HandleCreated+=(_,_)=>Caption(f);
        var area=Screen.FromPoint(Cursor.Position).WorkingArea;
        float dpi=f.DeviceDpi/96f;
        int dx=Math.Min((int)(width*dpi),area.Width-16);
        int dy=Math.Min((int)(height*dpi),area.Height-16);
        f.Size=new Size(dx,dy);
        f.MinimumSize=new Size(Math.Min(dx,(int)(750*dpi)),Math.Min(dy,(int)(550*dpi)));
        f.KeyPreview=true;
        f.KeyDown+=(_,e)=>{ if(e.KeyCode==Keys.Escape){e.Handled=true;f.Close();} };
    }

    internal static void Palette(Form form, HistoryGrid grid)
    {
        Caption(form);
        form.BackColor=Surface;
        form.ForeColor=Title;
        foreach(Control c in form.Controls)
        {
            c.BackColor=Surface;
            foreach(Control child in c.Controls)
                if(child is SurfaceButton) child.BackColor=Surface;
        }
        grid.Palette();
        form.Invalidate(true);
    }
}

internal sealed class HistoryGrid : DataGridView
{
    internal HistoryGrid(int headerHeight,int rowHeight,int padding)
    {
        DoubleBuffered=true;
        EnableHeadersVisualStyles=false;
        RowHeadersVisible=AllowUserToAddRows=AllowUserToResizeRows=AllowUserToDeleteRows=false;
        ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
        ColumnHeadersHeight=headerHeight;
        RowTemplate.Height=rowHeight;
        AutoGenerateColumns=false;
        AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        BorderStyle=BorderStyle.None;
        CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal;
        ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None;
        ReadOnly=true;
        MultiSelect=false;
        SelectionMode=DataGridViewSelectionMode.FullRowSelect;
        DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleRight;
        DefaultCellStyle.Padding=new Padding(padding,0,padding,0);
        ColumnHeadersDefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleRight;
        ColumnHeadersDefaultCellStyle.Padding=new Padding(padding,0,padding,0);
        Palette();
    }

    internal void Palette()
    {
        BackgroundColor=Sheet;
        GridColor=SoftLine;
        DefaultCellStyle.BackColor=Sheet;
        DefaultCellStyle.ForeColor=Title;
        DefaultCellStyle.SelectionBackColor=Selected;
        DefaultCellStyle.SelectionForeColor=Title;
        ColumnHeadersDefaultCellStyle.BackColor=ColumnHeadersDefaultCellStyle.SelectionBackColor=Raised;
        ColumnHeadersDefaultCellStyle.ForeColor=ColumnHeadersDefaultCellStyle.SelectionForeColor=Muted;
    }
    protected override void OnCellPainting(DataGridViewCellPaintingEventArgs e)
    {
        if (e.RowIndex!=-1 || e.ColumnIndex<0 || e.Graphics==null || e.CellStyle==null ||
            e.CellStyle.Alignment!=DataGridViewContentAlignment.MiddleRight)
        {
            base.OnCellPainting(e);
            return;
        }
        // The stock header reserves sort-glyph space to the right of every label.
        // Put the glyph before the text and use the same right inset as the numeric cells.
        e.Paint(e.CellBounds,DataGridViewPaintParts.All & ~DataGridViewPaintParts.ContentForeground);
        var rect=e.CellBounds;
        int right=e.CellStyle.Padding.Right+3;
        rect.Inflate(-right,0);
        var title=Convert.ToString(e.FormattedValue);
        var sort=Columns[e.ColumnIndex].HeaderCell.SortGlyphDirection;
        if (sort!=SortOrder.None) title=(sort==SortOrder.Ascending ? "↑  " : "↓  ")+title;
        TextRenderer.DrawText(e.Graphics,title,e.CellStyle.Font??Font,rect,Muted,TextFormatFlags.Right|
            TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|
            TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        e.Handled=true;
    }

    internal void Column(string id,string label,float fill,bool left=false,bool sortable=true)
    {
        var col=new DataGridViewTextBoxColumn {Name=id,HeaderText=label,FillWeight=fill,
            SortMode=sortable?DataGridViewColumnSortMode.Automatic:DataGridViewColumnSortMode.NotSortable};
        if(left) col.HeaderCell.Style.Alignment=col.DefaultCellStyle.Alignment=DataGridViewContentAlignment.MiddleLeft;
        if(id=="Chart") col.HeaderCell.Style.Alignment=DataGridViewContentAlignment.MiddleCenter;
        Columns.Add(col);
    }
}

// Summary cards are painted in one pass; refreshing data never adds window handles.
internal sealed class SummaryBand : Control
{
    internal readonly record struct Item(string Caption,string Value,Color Color,string Detail="");
    private Item[] _items=[];
    internal SummaryBand() { DoubleBuffered=true; ResizeRedraw=true; TabStop=false; BackColor=Surface; }
    internal void Set(params Item[] items)
    {
        if (_items.AsSpan().SequenceEqual(items)) return;
        _items=items;
        Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        if(_items.Length==0) return;
        var g=e.Graphics;
        float s=DeviceDpi/96f;
        float w=Width/s, h=Height/s;
        g.ScaleTransform(s,s);
        g.TextRenderingHint=System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        g.SmoothingMode=SmoothingMode.AntiAlias;
        float step=(w+10)/_items.Length;
        for (int i=0;i<_items.Length;i++)
        {
            var item=_items[i];
            float left=i*step+1, card=step-12;
            Box(g,new(left,2,card,h-12),12,Sheet,SoftLine);
            Box(g,new(left+14,17,6,6),3,item.Color);
            Label(g,item.Caption,left+27,20,card-35,12.5f,Muted);
            Label(g,item.Value,left+13,46,card-21,20,item.Color,true,StringAlignment.Near,true);
            if(item.Detail.Length!=0) Label(g,item.Detail,left+14,69,card-21,12,Muted);
        }
    }
}
