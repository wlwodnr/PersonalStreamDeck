partial class Editor {
    // Mouse capture keeps the preview local to this editor and supports Escape to cancel.
    sealed class WidgetList:Control {
        const int TopRow=60,RowHeight=36;
        readonly Editor host;
        static readonly int[] Glyphs=[0xE823,0xE706,0xE81C,0xE787,0xE916,0xE8D6,0xE767,0xE9E9,0xE950,0xE7F4,0xE977,0xE9D9,0xE91B,0xE8A7,0xE80F];
        static readonly int[] Entries=[..PanelLayout.Gallery,PanelLayout.Buttons];
        // These entries add a new item each time instead of moving the existing one.
        static bool Repeats(int id)=>PanelLayout.Repeatable(id)||id==PanelLayout.Buttons;
        int hover=-1,pressed=-1,previous;
        internal bool Dragging=>original!=null;
        Point anchor;
        Part[]? original;
        bool dragging,valid;
        public WidgetList(Editor editor){
            host=editor;DoubleBuffered=true;BackColor=Art.Panel;Cursor=Cursors.Hand;
            AccessibleName="위젯 목록";
        }
        int Row(Point p)=>ClientRectangle.Contains(p)&&p.Y>=TopRow&&p.Y<TopRow+RowHeight*Entries.Length?(p.Y-TopRow)/RowHeight:-1;
        protected override void OnPaint(PaintEventArgs e){
            var g=e.Graphics;Art.Quality(g);
            Art.Text(g,"위젯 목록",new(8,8,106,44),19,Art.Ink);
            int free=PanelLayout.FreeCells(host.Parts);
            Art.Text(g,$"빈칸 {free}",new(124,8,92,44),14,Art.Soft);
            Art.Text(g,"새로 넣으면 이 프로필에만 보여요.",new(6,606,214,24),13,Art.Soft);
            Art.Text(g,"고정 버튼은 모든 프로필에 보여요.",new(0,630,226,24),13,Art.Soft);
            for(int k=0;k<Entries.Length;k++){
                int i=Entries[k],y=TopRow+k*RowHeight;
                var item=Repeats(i)?PanelLayout.Defaults[PanelLayout.Frame]:host.Parts[i];
                string label=i==PanelLayout.Frame?"사진 · 영상":i==PanelLayout.Extra?"고정 버튼":i==PanelLayout.Buttons?"프로필 버튼":PanelLayout.Names[i];
                var color=item.Hidden?Art.Soft:Art.Focus;
                bool active=i==(host.id>=PanelLayout.Buttons||host.key!=null&&!host.display.Pinned(host.id)?PanelLayout.Buttons:!PanelLayout.Repeatable(host.id)?host.id:host.key==null?PanelLayout.Frame:PanelLayout.Extra);
                if(active||hover==k)Art.Box(g,new(6,y,Width-12,34),8,active?Art.Hover:Art.Control);
                Art.Text(g,((char)Glyphs[k]).ToString(),new(8,y,36,34),19,color,"Segoe MDL2 Assets");
                Art.Label(g,label,new(46,y,102,34),15,item.Hidden?Art.Soft:Art.Ink);
                Art.Text(g,PanelLayout.Span(item.Area).Replace(" ",""),new(144,y,43,34),13,Art.Soft);
                Art.Text(g,item.Hidden?"＋":"−",new(184,y,35,34),21,item.Hidden?Art.Focus:Art.Soft);
            }
        }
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
            int id=host.display.Allocate(original,Entries[pressed]);
            valid=false;
            if(id<0)return;
            host.id=id;var next=original;
            if(host.canvas.ClientRectangle.Contains(local)){
                var p=new Point(local.X*4/3,local.Y*4/3);
                next=Placement(original,id,p);
                valid=!next[id].Hidden&&host.display.LayoutError(next)==null;
            }
            Cursor=valid?Cursors.SizeAll:Cursors.No;
            host.ShowDraft(next);
        }
        protected override void OnMouseUp(MouseEventArgs e){
            if(original==null||e.Button!=MouseButtons.Left)return;
            if(dragging)Preview(e.Location);
            bool drop=dragging&&valid;
            bool click=!dragging&&Row(e.Location)==pressed;
            int template=Entries[pressed],index=host.display.Allocate(original,template);
            var before=original;var next=host.Parts;
            host.Parts=before;original=null;
            pressed=-1;dragging=false;Capture=false;Cursor=Cursors.Hand;
            if(drop){host.id=index;host.Set(next);return;}
            host.SelectPart(previous);
            if(!click)return;
            if(template==PanelLayout.Buttons)host.AddProfileButton();
            else if(PanelLayout.Repeatable(template)){
                if(index<0||PanelLayout.FreeArea(before,index) is not Rectangle area){host.Note("위젯을 놓을 공간이 부족해요.",true);return;}
                next=[..before];next[index]=PanelLayout.Create(template,index) with{Area=area,Hidden=false};
                host.display.FitButtons(next);host.id=index;host.Set(next);
            }else if(anchor.X>=184)host.ToggleWidget(index);
            else host.SelectPart(index);
        }
        protected override bool ProcessCmdKey(ref Message msg,Keys keyData){
            if(keyData==Keys.Escape&&original!=null){CancelDrag();return true;}
            return base.ProcessCmdKey(ref msg,keyData);
        }
        protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)CancelDrag();}
        internal void CancelDrag(){
            if(original==null)return;
            host.Parts=original;original=null;dragging=false;pressed=-1;Capture=false;
            Cursor=Cursors.Hand;host.SelectPart(previous);
        }
        Part[] Placement(Part[] start,int id,Point p){
            var next=(Part[])start.Clone();
            var item=Repeats(Entries[pressed])?PanelLayout.Create(Entries[pressed],id):start[id];
            int w=item.Area.Width/PanelLayout.W,h=item.Area.Height/PanelLayout.H;
            int x=Math.Clamp((p.X-PanelLayout.Left)/PanelLayout.W,0,PanelLayout.Cols-w);
            int y=Math.Clamp((p.Y-PanelLayout.Top)/PanelLayout.H,0,PanelLayout.Rows-h);
            var area=PanelLayout.Cells(x,y,w,h);
            int hit=PanelLayout.Hit(start,p);
            if(!item.Hidden&&hit>=0&&hit!=id&&start[hit].Area.Size==item.Area.Size){
                next[hit]=start[hit] with{Area=item.Area};area=start[hit].Area;
            }
            if(id>=PanelLayout.Buttons){
                // A new profile button takes the cell. A button already there moves to a free one.
                if(PanelLayout.FreeCells(start)==0||hit is >=0 and <PanelLayout.Buttons)return start;
                if(hit>=0)next[hit]=start[hit] with{Area=Rectangle.Empty};
                item=start[id] with{Interaction=item.Interaction};
            }
            next[id]=item with{Area=area,Hidden=false};
            host.display.FitButtons(next);
            return next;
        }
    }
}
