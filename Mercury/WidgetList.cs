partial class Editor {
    internal sealed partial class LayoutEditor {
        // Mouse capture keeps the preview local to this editor and supports Escape to cancel.
        sealed class WidgetList:Control {
            const int TopRow=60,RowHeight=40;
            readonly LayoutEditor host;
            static readonly int[] Glyphs=[0xE823,0xE8D6,0xE767,0xE950,0xE7F4,0xE977,0xE787,0xE916,0xE91B,0xE8A7];
            int hover=-1,pressed=-1,previous;
            Point anchor;
            Part[]? original;
            bool dragging,valid;
            public WidgetList(LayoutEditor editor){
                host=editor;DoubleBuffered=true;BackColor=Art.Panel;Cursor=Cursors.Hand;
                AccessibleName="위젯 목록";
            }
            int Row(Point p)=>ClientRectangle.Contains(p)&&p.Y>=TopRow&&p.Y<TopRow+RowHeight*PanelLayout.Gallery.Length?(p.Y-TopRow)/RowHeight:-1;
            protected override void OnPaint(PaintEventArgs e){
                var g=e.Graphics;Art.Quality(g);
                Art.Text(g,"위젯 목록",new(8,8,106,44),19,Art.Ink);
                int free=host.Parts.Count(p=>!p.Hidden&&p.Area.IsEmpty)>0?0:PanelLayout.FreeCount(host.Parts)-host.Parts.Skip(PanelLayout.Buttons).Count(p=>!p.Hidden);
                Art.Text(g,$"빈칸 {Math.Max(0,free)}",new(124,8,92,44),14,Art.Soft);
                Art.Text(g,"사진과 버튼은 여러 번",new(6,471,214,26),14,Art.Soft);
                Art.Text(g,"추가할 수 있어요.",new(6,497,214,26),14,Art.Soft);
                for(int k=0;k<PanelLayout.Gallery.Length;k++){
                    int i=PanelLayout.Gallery[k],y=TopRow+k*RowHeight;
                    bool repeat=PanelLayout.Repeatable(i);
                    var item=repeat?PanelLayout.Defaults[i]:host.Parts[i];
                    string label=i==PanelLayout.Frame?"사진 · GIF":i==PanelLayout.Extra?"상호작용 버튼":PanelLayout.Names[i];
                    var color=item.Hidden?Art.Soft:item.Highlight;
                    if(host.id==i||hover==k)Art.Box(g,new(6,y,Width-12,38),11,host.id==i?Art.C("#414568"):Art.C("#343447"));
                    Art.Text(g,((char)Glyphs[k]).ToString(),new(8,y,36,38),19,color,"Segoe MDL2 Assets");
                    TextRenderer.DrawText(g,label,Font,new Rectangle(46,y,102,38),item.Hidden?Art.Soft:Art.Ink,
                        TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPadding|TextFormatFlags.EndEllipsis);
                    Art.Text(g,PanelLayout.Span(item.Area).Replace(" ",""),new(144,y,43,38),13,Art.Soft);
                    Art.Text(g,item.Hidden?"＋":"−",new(184,y,35,38),21,item.Hidden?FocusColor:Art.Soft);
                }
            }
            static readonly Color FocusColor=Art.C("#9BBDFF");
            protected override void OnMouseLeave(EventArgs e){hover=-1;Invalidate();}
            protected override void OnMouseDown(MouseEventArgs e){
                if(e.Button!=MouseButtons.Left||Row(e.Location)<0)return;
                anchor=e.Location;pressed=Row(anchor);previous=host.id;
                original=host.Parts;Capture=true;Focus();
            }
            protected override void OnMouseMove(MouseEventArgs e){
                int row=Row(e.Location);
                if(row!=hover){hover=row;Invalidate();}
                if(original==null||pressed<0)return;
                if(!dragging&&Math.Abs(e.X-anchor.X)+Math.Abs(e.Y-anchor.Y)<6)return;
                dragging=true;Preview(e.Location);
            }
            void Preview(Point cursor){
                if(original==null)return;
                var local=host.canvas.PointToClient(PointToScreen(cursor));
                int id=PanelLayout.Allocate(original,PanelLayout.Gallery[pressed]);
                valid=false;
                if(id<0)return;
                host.id=id;host.Parts=original;
                if(host.canvas.ClientRectangle.Contains(local)){
                    var p=new Point(local.X*4/3,local.Y*4/3);
                    host.Parts=Placement(original,id,p);
                    valid=host.view.LayoutError(host.Parts)==null;
                }
                Cursor=valid?Cursors.SizeAll:Cursors.No;
                host.RefreshPreview();
            }
            protected override void OnMouseUp(MouseEventArgs e){
                if(original==null||e.Button!=MouseButtons.Left)return;
                if(dragging)Preview(e.Location);
                bool drop=dragging&&valid;
                bool click=!dragging&&Row(e.Location)==pressed;
                int template=PanelLayout.Gallery[pressed],index=PanelLayout.Allocate(original,template);
                var next=host.Parts;
                host.Parts=original;original=null;
                pressed=-1;dragging=false;Capture=false;Cursor=Cursors.Hand;
                if(index<0){host.SelectPart(previous);return;}
                if(drop){host.id=index;host.Set(next);}
                else if(click){
                    if(PanelLayout.Repeatable(template)){
                        var area=PanelLayout.FreeArea(host.Parts,index);
                        if(area==null){host.hint.Text="위젯을 놓을 공간이 부족해요.";return;}
                        host.id=index;
                        host.UpdatePart(PanelLayout.Create(template,index) with{Area=area.Value,Hidden=false});
                    }else if(anchor.X>=184)host.ToggleWidget(index);
                    else host.SelectPart(index);
                }else{host.SelectPart(previous);}
            }
            protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
                if(keyData==Keys.Escape&&original!=null){Capture=false;return true;}
                return base.ProcessCmdKey(ref msg,keyData);
            }
            protected override void OnMouseCaptureChanged(EventArgs e){
                if(Capture||original==null)return;
                host.Parts=original;original=null;dragging=false;pressed=-1;
                Cursor=Cursors.Hand;host.SelectPart(previous);
            }
            Part[] Placement(Part[] start,int id,Point p){
                var next=(Part[])start.Clone();
                var item=PanelLayout.Repeatable(id)?PanelLayout.Create(PanelLayout.Gallery[pressed],id):start[id];
                int w=item.Area.Width/PanelLayout.W,h=item.Area.Height/PanelLayout.H;
                int x=Math.Clamp((p.X-PanelLayout.Left)/PanelLayout.W,0,PanelLayout.Cols-w);
                int y=Math.Clamp((p.Y-PanelLayout.Top)/PanelLayout.H,0,PanelLayout.Rows-h);
                var area=PanelLayout.Cells(x,y,w,h);
                int hit=PanelLayout.Hit(start,p);
                if(!item.Hidden&&hit>=0&&hit!=id&&start[hit].Area.Size==item.Area.Size){
                    next[hit]=start[hit] with{Area=item.Area};area=start[hit].Area;
                }
                next[id]=item with{Area=area,Hidden=false};
                host.view.FitButtons(next);
                return next;
            }
        }
    }
}
