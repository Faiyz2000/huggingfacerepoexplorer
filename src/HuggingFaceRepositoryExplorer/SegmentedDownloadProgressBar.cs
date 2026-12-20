using System.Drawing.Drawing2D;
namespace HuggingFaceRepositoryExplorer;
public sealed class SegmentedDownloadProgressBar:Control
{
 private double _fileProgress,_repositoryProgress;
 private static readonly Color TrackColor=Color.FromArgb(38,50,65);
 private static readonly Color FileColor=Color.FromArgb(57,255,20);
 private static readonly Color RepositoryColor=Color.FromArgb(0,153,255);
 public SegmentedDownloadProgressBar()
 {
  SetStyle(ControlStyles.UserPaint|ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.ResizeRedraw,true);
  BackColor=Color.FromArgb(17,24,39);ForeColor=Color.White;Height=30;MinimumSize=new Size(220,28);
 }
 public void SetProgress(double file,double repository)
 {
  _fileProgress=Math.Clamp(file,0,1);_repositoryProgress=Math.Clamp(repository,0,1);Invalidate();
 }
 public void ResetProgress()=>SetProgress(0,0);
 protected override void OnPaint(PaintEventArgs e)
 {
  base.OnPaint(e);e.Graphics.SmoothingMode=SmoothingMode.AntiAlias;
  int inset=2,gap=3,laneHeight=Math.Max(10,(ClientSize.Height-inset*2-gap)/2),width=Math.Max(0,ClientSize.Width-inset*2);
  DrawLane(e.Graphics,new Rectangle(inset,inset,width,laneHeight),_fileProgress,FileColor,"CURRENT FILE");
  DrawLane(e.Graphics,new Rectangle(inset,inset+laneHeight+gap,width,laneHeight),_repositoryProgress,RepositoryColor,"WHOLE REPOSITORY");
 }
 private static void DrawLane(Graphics graphics,Rectangle bounds,double fraction,Color fill,string label)
 {
  using(var track=new SolidBrush(TrackColor))graphics.FillRectangle(track,bounds);
  int filled=(int)Math.Round(bounds.Width*fraction);
  if(filled>0){using var brush=new SolidBrush(fill);graphics.FillRectangle(brush,new Rectangle(bounds.X,bounds.Y,Math.Min(filled,bounds.Width),bounds.Height));}
  string text=$"{label}  {fraction*100:0.0}%";
  using var font=new Font("Segoe UI Semibold",7.5F,FontStyle.Bold);
  var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis;
  TextRenderer.DrawText(graphics,text,font,bounds,Color.White,flags);
  using var border=new Pen(Color.FromArgb(75,85,99));graphics.DrawRectangle(border,bounds.X,bounds.Y,Math.Max(0,bounds.Width-1),Math.Max(0,bounds.Height-1));
 }
}