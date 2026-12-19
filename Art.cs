using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.IO;

namespace DailyPaper {
    enum DayPart { Dawn, Day, Sunset, Night }
    // A one-shot WPF animation inside the existing card. No timer or overlay window.
    sealed class Confetti : FrameworkElement {
        static readonly DependencyProperty Phase=DependencyProperty.Register("Phase",typeof(double),
            typeof(Confetti),new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
        static readonly Brush[] Ink={Art.Color("FF9076"),Art.Color("FFC543"),Art.Color("38B698"),
            Art.Color("83B5FF"),Art.Color("CF90F5"),Art.Color("FC7D9F")};
        internal void Play(Action finished) {
            var motion=new DoubleAnimation(0,1,TimeSpan.FromSeconds(1.95)){FillBehavior=FillBehavior.Stop};
            Timeline.SetDesiredFrameRate(motion,30);
            motion.Completed+=(s,e)=>finished();
            BeginAnimation(Phase,motion);
        }
        protected override void OnRender(DrawingContext d) {
            double phase=(double)GetValue(Phase);
            if(phase<=0 || phase>=1)return;
            d.PushClip(new RectangleGeometry(new Rect(0,0,ActualWidth,ActualHeight),19,19));
            DrawBurst(d,phase,ActualWidth,ActualHeight);
            d.Pop();
        }
        internal static void DrawBurst(DrawingContext d,double phase,double width,double height) {
            for(int i=0;i<54;i++) {
                double t=phase-(i%7)*.016;
                if(t<=0)continue;
                double angle=i*2.39996, side=i%2==0?1:-1;
                double x=width*.5+side*(width*.47-t*(115+230*(.5+.5*Math.Sin(angle))))+8*Math.Sin(angle+t*13);
                double y=139-(250+230*(.5+.5*Math.Cos(angle)))*t+(height+110)*t*t;
                if(x<0||x>width||y<0||y>height)continue;
                d.PushOpacity(Math.Min(.95,(1-phase)*4));
                d.PushTransform(new TranslateTransform(x,y));
                d.PushTransform(new RotateTransform(i*67+t*485*side));
                double half=1+1.6*Math.Abs(Math.Sin(angle+t*14));
                if(i%5==1)d.DrawEllipse(Ink[i%Ink.Length],null,new Point(0,0),2.6,2.6);
                else d.DrawRoundedRectangle(Ink[i%Ink.Length],null,new Rect(-half,-4,half*2,8),1,1);
                d.Pop();d.Pop();d.Pop();
            }
        }
    }
    class Art : FrameworkElement {
        internal DayPart Sky=DayPart.Day;
        internal double Growth;
        internal static DayPart AtHour(int hour) =>
            hour<5 || hour>=20 ? DayPart.Night : hour<9 ? DayPart.Dawn :
            hour<17 ? DayPart.Day : DayPart.Sunset;
        readonly string kind, tint;
        public static SolidColorBrush Color(string s) {
            var b = (SolidColorBrush)new BrushConverter().ConvertFromString("#"+s);
            b.Freeze();
            return b;
        }
        public Art(string name,double size=22,string color="42655D") {
            kind=name; tint=color; Width=size; Height=name=="scene" ? 140 : size;
            IsHitTestVisible=false;
        }
        protected override void OnRender(DrawingContext d) {
            double scale=kind=="scene"?1:Width/24;
            d.PushTransform(new ScaleTransform(scale,scale));
            void P(string s,string fill=null,string line=null,double thick=1.6) {
                var pen = line==null ? null : new Pen(Color(line),thick) {
                    StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};
                d.DrawGeometry(fill==null?null:Color(fill),pen,Geometry.Parse(s));
            }
            void L(string s,double w=1.8) => P(s,null,tint,w);
            void Dot(double x,double y,double r,string c) => d.DrawEllipse(Color(c),null,new Point(x,y),r,r);
            void Box(double x,double y,double w,double h,double r,string c) =>
                d.DrawRoundedRectangle(Color(c),null,new Rect(x,y,w,h),r,r);
            switch(kind) {
                case "scene":
                    bool night=Sky==DayPart.Night, dusk=Sky==DayPart.Sunset, dawn=Sky==DayPart.Dawn;
                    string Shade(string day,string morning,string evening,string stars)=>
                        night?stars:dusk?evening:dawn?morning:day;
                    d.PushClip(new RectangleGeometry(new Rect(0,0,352,140)));
                    var sky=new LinearGradientBrush(Color(Shade("C9EBFA","BFE8E7","E4B7D2","182948")).Color,
                        Color(Shade("FFF8D9","FFF0BA","FFDE99","5B649F")).Color,85);
                    sky.GradientStops.Add(new GradientStop(Color(Shade("E7F7FA","FFE8CF","FFBE9A","384B7D")).Color,.68));
                    d.DrawRectangle(sky,null,new Rect(0,0,352,140));
                    if(night) {
                        foreach(var p in new[]{(17,14),(113,16),(151,40),(182,20),(191,74),(282,51),(313,68),(336,55),(161,92),(245,86),(84,81)})
                            Dot(p.Item1,p.Item2,1.05,"C9E9F7FF");
                        foreach(var p in new[]{(153,17),(178,59),(208,35),(266,62),(327,47),(131,94)}){
                            d.PushTransform(new TranslateTransform(p.Item1,p.Item2));
                            P("M0 -4 Q.5 -.5 3.2 0 Q.5 .5 0 4 Q-.5 .5 -3.2 0 Q-.5 -.5 0 -4","FFEDAC");
                            d.Pop();
                        }
                        Dot(224,66,29,"14FFE3A0");Dot(224,66,23,"22FFEFAC");
                        P("M229 49 A18 18 0 1 0 241 74 A16 16 0 0 1 229 49Z","FFF0B7");
                    } else {
                        int sunY=dusk?88:dawn?83:71;
                        Dot(226,sunY,32,"56FFF2BE");Dot(226,sunY,25,"77FFF3B5");
                        Dot(226,sunY,19,Shade("FFCA58","FFB974","FFEB96","FFF1CA"));
                        P("M178 30 Q182 30 186 34 Q189 29 194 29 M203 40 Q207 40 210 43 Q213 39 217 39",null,dusk?"9A5A57":"60878B",1.5);
                    }
                    P("M136 58 Q139 51 149 51 C156 35 175 39 179 49 Q191 48 195 58Z",night?"334F669D":"91FFFFFF");
                    P("M262 62 Q268 53 280 55 Q295 39 310 55 Q322 54 329 62Z",night?"485875A5":"ABFFFFFF");
                    P("M95 141 C155 140 187 84 228 97 Q263 110 288 88 Q322 71 360 89 L360 145 95 145Z",Shade("B3DDC8","BEDEBE","EFAB79","545F92"));
                    P("M150 140 C217 78 257 141 357 85 L359 145Z",Shade("84C6AC","95C7A7","C38476","3A5079"));
                    void Tree(double x,double y,double k,string c) {
                        d.PushTransform(new TranslateTransform(x,y));
                        d.PushTransform(new ScaleTransform(k,k));
                        P("M-12 -7 C-12 -19 -8 -40 0 -41 C9 -42 14 -14 12 -7 C9 4 -11 4 -12 -7Z",c);
                        P("M0 6 L0 -22 M0 -8 L-5 -14 M0 -13 L5 -18",null,night?"183951":"396F65",1.8);
                        d.Pop();d.Pop();
                    }
                    Tree(324,100,1.12,Shade("46967F","4F9B8C","518A76","25676D"));
                    Tree(344,102,.72,Shade("68B298","6EB898","88A670","44868A"));
                    Tree(240,110,.75,Shade("5BA88E","61A885","768D64","326B78"));
                    Box(293,67,7,18,1,night?"925E69":"BD6D50");Box(292,66,9,3,1,night?"694E65":"965B4B");
                    P("M251 86 L268 69 307 84 307 111 251 111Z",night?"D69F85":"FFEBD2");
                    P("M282 85 H307 V110 H282Z",night?"966775":"F6CD9D");
                    P("M246 89 L265 66 H294 L313 89 H282 L265 71 L251 89Z",night?"AE5462":"E67E52");
                    P("M246 89 L265 66 L283 89",null,night?"783B54":"B7553E",3);
                    Box(260,94,10,17,5,night?"543B54":"835C4F");
                    if(night||dusk){Dot(265,85,9,"45FFF28B");Dot(294,98,12,"4EFFDE68");}
                    Dot(265,85,3.8,night||dusk?"FFF1A9":"7DB8B8");
                    Box(289,93,10,10,1,night||dusk?"FFEA88":"579293");P("M294 93 V103 M289 98 H299",null,night?"AE6948":"FFEFCE",1.5);
                    P("M145 140 Q217 100 265 108 Q307 111 353 95 V141Z",Shade("B8D875","C3D892","D2B56D","477F79"));
                    P("M264 108 C250 118 278 116 262 127 L274 133 C291 115 257 119 269 108Z",night?"BAB897":"FFEBB8");
                    P("M155 140 Q181 118 217 121 C277 123 291 129 352 111 L352 140Z",Shade("79BA86","86C597","90A275","306965"));
                    P("M236 140 Q289 120 352 129 V140Z",Shade("519F80","5CA881","618B69","255867"));
                    void Flower(double x,double y,double height,double stage,string petal) {
                        d.PushTransform(new TranslateTransform(x,y));
                        double stem=6+height*Math.Min(1,stage*1.55);
                        double spread=Math.Min(1,.52+stage);
                        d.PushTransform(new ScaleTransform(spread,stem/22));
                        string leaf=night?"8DDEA9":"288363";
                        P("M0 0 Q2 -10 0 -22",null,leaf,1.6);
                        P("M1 -5 Q-8 -3 -9 -15 Q-1 -15 1 -5Z",leaf);
                        P("M1 -9 Q0 -19 10 -20 Q10 -8 1 -9Z",night?"60B494":"57AB50");
                        d.Pop();
                        if(stage>.23) {
                            d.PushTransform(new TranslateTransform(0,-stem));
                            double scale=Math.Min(1,height/20)*(.24+.76*stage);
                            d.PushTransform(new ScaleTransform(scale,scale));
                            if(stage<.66) {
                                Dot(0,-1,5,petal);
                                P("M0 3 Q-4 3 -5 -1 Q-1 -1 0 1 Q2 -1 5 -1 Q4 3 0 3Z",leaf);
                            } else {
                                for(int j=0;j<6;j++){
                                    double theta=j*Math.PI/3;
                                    Dot(Math.Cos(theta)*5,Math.Sin(theta)*5,3.65,petal);
                                }
                                Dot(0,0,3.65,"E89337");Dot(-.5,-.5,2.7,"FFCF58");
                            }
                            d.Pop();d.Pop();
                        }
                        d.Pop();
                    }
                    double done=Growth;
                    Flower(173,138,33,done,"FFF8F2");
                    Flower(191,137,19,done,"FF9A8B");
                    var beds=new[]{(219,133),(316,120),(334,118),(242,134),(297,135),(205,124),(330,138)};
                    for(int i=0;i<beds.Length;i++){
                        var pos=beds[i];double stage=Math.Max(0,Math.Min(1,done*beds.Length-i));
                        Flower(pos.Item1,pos.Item2,8+i%3*2,stage,i%3==0?"FFFDF2":i%3==1?"FFB6AE":"FFE488");
                    }
                    if(done>=1) {
                        P("M154 90 Q144 91 146 82 Q152 82 154 90 Q157 80 163 84 Q163 91 154 90",night?"FFE69A":"F1925F");
                        P("M153 87 L155 92",null,"7D5A49",1.5);
                    }
                    d.Pop(); break;
                case "logo":
                    Box(0,0,24,24,6,"218C76");
                    P("M4.6 12.2 L10.2 17.8 L19.5 7.4",null,"FFFFFF",3.1);
                    P("M5 8 Q6 3 12 4 Q10 9 5 8","FFDB80");break;
                case "leaf":
                    P("M12 15 Q2 16 2 6 Q11 6 12 15Z","FBDB88");
                    P("M12 12 Q12 2 22 2 Q23 11 12 12Z","D6F8CC");
                    P("M12 21 V12",null,"E9FBD6",2);break;
                case "tree":
                    Box(10,12,4,10,1,"986743");
                    P("M12 2 L4 13 H7 L2.8 18 H21 L17 13 H20Z","329675");
                    P("M12 1 L4.5 12 H19.5Z","69C390");break;
                case "sprout":
                    P("M12 20 Q12 11 8 9 M12 16 L17 8",null,"45885C",1.8);
                    P("M11 13 Q2 14 2 5 Q11 5 11 13","9BC555");P("M13 11 Q13 2 22 2 Q23 10 13 11","52AE74");
                    P("M2 21 Q5 16 12 17 Q18 16 22 21Z","D99B60");break;
                case "water":
                    P("M16 9 C23 4 25 17 17 16 M7 10 C6 1 17 1 16 10",null,"408EB7",1.9);
                    P("M9 15 L3 9 L1 10 L7 19Z","448EBB");Box(6,8,12,12,2,"68B9DB");
                    P("M6 9 H18",null,"397FAD",1.7);Dot(12,14,2.1,"DAF6FA");break;
                case "fish":
                    P("M9 13 L2 7 V17Z M8 10 L9 4 16 8","6285B2");
                    P("M5 12 Q14 1 23 12 Q14 23 5 12Z","67B8CC");Dot(18,11,1.3,"285B74");
                    P("M10 13 L14 11 13 15Z","4784AC");Dot(20,4,1.6,"9FD9EC");break;
                case "mail":
                    Box(2,5,20,15,3,"F4B952");P("M3 7 L12 14 21 7",null,"FFF0BE",2);
                    P("M16 1 L18 4 22 5 19 8 20 12 16 10 12 12 13 8 10 5 14 4Z","EC8756");break;
                case "prints":
                    d.PushTransform(new RotateTransform(-18,8,15));
                    Box(3,8,8,10,4,"5C9ED6");Box(4,19,6,4,2,"4380BF");Dot(6,11,1.4,"C7EBFE");d.Pop();
                    d.PushTransform(new RotateTransform(18,16,8));
                    Box(13,1,8,10,4,"78BFE8");Box(14,12,6,4,2,"4380BF");Dot(15.7,4.2,1.3,"E0F5FF");d.Pop();break;
                case "gift":
                    P("M12 9 C0 5 9 -3 12 8 C15 -3 24 5 12 9",null,"DD637C",2);
                    Box(3,9,18,13,2,"EF8593"); Box(1.5,7,21,5,1.6,"E36780");Box(10,7,4,15,1,"FFDB83");break;
                case "planet":
                    Dot(12,12,8,"8976D6");
                    P("M5 10 Q10 13 18 7 Q14 1 7 6Z","B3A2F5");
                    P("M4 13 C-5 24 27 9 22 6 L20 6",null,"E9A549",2);
                    Dot(5,4,1.5,"F4C055");Dot(18,20,1.3,"AC99E7");break;
                case "pot":
                    Box(1,12,22,3,1,"6C818B");Box(4,10,16,11,4,"EA8953");
                    Box(6,12,2,6,1,"FFC680");Box(9,5,6,3,1,"547078");
                    P("M3 10 Q12 4 21 10Z","F6A73B");Box(2,9,20,2,1,"CE653C");
                    P("M6 6 Q8 5 6 2 M17 6 Q19 5 17 2",null,"94BDB9",1.3);break;
                case "shop":
                    Box(3,8,18,13,1,"ECAA61");Box(5,12,7,6,1,"FFEDBD");Box(14,12,5,9,1,"477D85");
                    P("M5 3 H19 L23 9 H1Z","2EA598");
                    P("M8 3 H11 V9 H6Z M13 3 H16 L18 9 H13Z","FFEFCE");
                    for(int i=0;i<5;i++)Box(1+i*4.4,8,4.4,3.3,1.5,i%2==0?"208F80":"FFEFCE");break;
                case "star":
                    P("M12 2 L15 8.3 22 9.1 16.9 14 18.3 21.3 12 17.8 5.7 21.3 7.1 14 2 9.1 9 8.3Z",tint);break;
                case "bell":
                    L("M4 17 H20 Q18 14 18 10 A6 6 0 0 0 6 10 Q6 14 4 17 Z M10 20 Q12 22 14 20 M12 2 V4");break;
                case "grip":
                    for(int j=0;j<3;j++){Dot(8,6+6*j,1.8,tint);Dot(16,6+6*j,1.8,tint);}break;
                case "pin":L("M8 3 H16 M9 3 L8 11 5 14 V15 H19 V14 L16 11 15 3 M12 15 V21");break;
                case "dots":Dot(5,12,1.7,tint);Dot(12,12,1.7,tint);Dot(19,12,1.7,tint);break;
                case "close":L("M6 6 L18 18 M6 18 L18 6");break;
                case "check":L("M4 12 L10 18 L20 6",2.5);break;
                case "calendar":L("M6 5 H18 Q21 5 21 8 V18 Q21 21 18 21 H6 Q3 21 3 18 V8 Q3 5 6 5 M3 10 H21 M8 3 V7 M16 3 V7");break;
                case "loop":L("M4 10 A8 8 0 0 1 19 8 L20 4 M20 8 H15 M20 14 A8 8 0 0 1 5 16 L4 20 M4 16 H9");break;
                case "edit":L("M4 16 L16 4 Q17 3 18 4 L20 6 Q21 7 20 8 L8 20 L3 21Z M14 6 L18 10");break;
                case "trash":L("M3 6 H21 M6 6 L7 21 H17 L18 6 M9 6 V3 H15 V6 M10 10 V17 M14 10 V17");break;
                case "add":L("M12 4 V20 M4 12 H20",2.2);break;
                case "enter":L("M5 12 L12 5 L19 12 M12 5 V20",2.4);break;
                case "drop":L("M6 9 L12 15 L18 9");break;
                case "clock":L("M12 4 A8 8 0 1 0 12.01 4 M12 8 V12 L15 14");break;
            }
            d.Pop();
        }
    }
}
