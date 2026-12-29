using System;
using System.Globalization;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;

namespace RecycleMiao
{
    // A small declarative palette, never code or a URL. All geometry comes from the bundled drawings.
    internal sealed class Coat
    {
        [DataContract] sealed class Recipe
        {
            [DataMember] public string pattern { get; set; }
            [DataMember] public string fur { get; set; }
            [DataMember] public string markings { get; set; }
            [DataMember] public string eyes { get; set; }
            [DataMember] public string tail { get; set; }
        }
        struct RGB
        {
            public double R,G,B;
            public static RGB Parse(string text,string label)
            {
                int n;
                if(text==null || text.Length!=7 || text[0]!='#' ||
                    !int.TryParse(text.Substring(1),NumberStyles.AllowHexSpecifier,CultureInfo.InvariantCulture,out n))
                    throw new InvalidDataException("skin.json 中 "+label+" 应为 #RRGGBB 颜色。");
                return new RGB{R=n>>16,G=(n>>8)&255,B=n&255};
            }
            public static RGB Mix(RGB a, RGB b, double t)
            {
                return new RGB{R=a.R+(b.R-a.R)*t,G=a.G+(b.G-a.G)*t,B=a.B+(b.B-a.B)*t};
            }
        }
        readonly RGB fur,mark,eyes,tail;
        readonly string pattern;
        internal Coat(Stream source)
        {
            Recipe r;
            try {
                using(var reader=new StreamReader(source,new System.Text.UTF8Encoding(false,true),true))
                using(var utf8=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(reader.ReadToEnd())))
                    r=(Recipe)new DataContractJsonSerializer(typeof(Recipe)).ReadObject(utf8);
            } catch(Exception){throw new InvalidDataException("skin.json 不是有效的 JSON，请检查双引号和逗号。");}
            if(r==null) throw new InvalidDataException("skin.json 内容为空。");
            pattern=r.pattern??"classic";
            if(pattern!="classic" && pattern!="tuxedo" && pattern!="point" && pattern!="solid")
                throw new InvalidDataException("pattern 只支持 classic、tuxedo、point、solid。");
            fur=RGB.Parse(r.fur,"fur");
            mark=RGB.Parse(r.markings??r.fur,"markings");
            eyes=RGB.Parse(r.eyes??"#AB703C","eyes");
            tail=RGB.Parse(r.tail??r.markings??r.fur,"tail");
        }

        // Nose, eye-line rotation and left/right iris centres in each front-facing drawing.
        // Closed eyes have no iris targets. The final 12 poses share a right-facing profile.
        static readonly int[,] Points={
            {162,139,0,122,125,199,125},{161,139,0,120,132,200,132},
            {161,139,0,0,0,0,0},{165,132,29,136,104,204,145},
            {185,93,-9,142,93,215,82},{178,90,-8,129,91,208,82},
            {177,134,-3,0,0,0,0},{175,121,-9,133,120,207,108},
            {166,123,-16,122,125,199,103},{173,107,-13,128,110,201,91},
            {197,157,-7,0,0,0,0},{185,169,0,0,0,0,0},
            {111,226,8,83,205,153,216},{124,187,-5,83,176,156,168},
            {151,204,-21,0,0,0,0},{188,91,0,0,0,0,0}
        };
        static readonly int[] SideX={303,303,303,303,303,303,303,303,303,310,310,306};
        static readonly int[] SideY={149,153,154,151,151,150,150,149,168,141,155,166};
        static readonly double[] Cos=new double[16],Sin=new double[16];
        static Coat()
        {
            for(int i=0;i<16;i++){
                double a=Points[i,2]*Math.PI/180; Cos[i]=Math.Cos(a);Sin[i]=Math.Sin(a);
            }
        }
        static double Clamp(double v){return Math.Max(0,Math.Min(v,1));}
        static double Soft(double x){double t=Clamp(x);return t*t*(3-2*t);}
        static double Square(double x){return x*x;}
        static byte Channel(double value){return (byte)Math.Min(255,Math.Max(0,value+.5));}

        // Tint once while decoding. Alpha, outlines, scarf, bell, pink pads and catchlights stay separate.
        internal void Tint(int f,int x,int y,byte[] px,int i)
        {
            double b=px[i],g=px[i+1],r=px[i+2];
            if(r<53 || g>=r || b>g)return;
            bool side=f>=16;
            double dx,dy,iris=9;
            if(side)
            {
                dx=x-SideX[f-16];dy=y-SideY[f-16];
                iris=Square(dx/14)+Square(dy/21);
            }
            else
            {
                int u=x-Points[f,0],v=y-Points[f,1];
                dx=u*Cos[f]+v*Sin[f];dy=v*Cos[f]-u*Sin[f];
                if(Points[f,3]!=0)
                {
                    double ry=f==1?14:21;
                    iris=Math.Min(Square((x-Points[f,3])/19.0)+Square((y-Points[f,4])/ry),
                                  Square((x-Points[f,5])/19.0)+Square((y-Points[f,6])/ry));
                }
            }
            if(iris<1.4)
            {
                if(r-g<19||r>238)return;
                double k=Soft((1.42-iris)*2.5)*Soft((r-62)/68);
                double light=.35+.75*Clamp((r-82)/134);
                px[i]=Channel(b+(eyes.B*light-b)*k);px[i+1]=Channel(g+(eyes.G*light-g)*k);
                px[i+2]=Channel(r+(eyes.R*light-r)*k);return;
            }
            // Gold bell, scarf stitches, and soft pinks.
            if((g-b)>(r-g)*1.23+13 && g-b>35)return;
            if(side && x>245 && x<303 && y>=195 && y<255 && g-b>r-g+4)return;
            if(!side && f!=12 && f!=13 && f!=14 && y>=184 && y<225 && x>129 && x<212 && g-b>r-g+4)return;
            double tint=Soft((r-60)/78)*Soft((g-42)/66);
            double red=(r-g)-(g-b)*1.28;
            tint*=1-.94*Soft((red-15)/30);
            if(tint<.005)return;
            double stripe=Soft((r-b-56)/72)*Soft((r-g-17)/34);
            double mask=stripe,tailZone=0;
            if(side)tailZone=Soft((166-x)/19.0)*Soft((202-y-.70*(x-117))/22.0);
            else if(f==12)tailZone=Soft((105-y)/23.0)*Soft((x-118)/30.0);
            else if(f==13||f==14)tailZone=Soft((x-(f==13?181:155))/26.0)*Soft((y-178)/30.0);
            else tailZone=Soft((108-x)/23.0)*Soft((y-177)/22.0);
            if(pattern=="tuxedo")
            {
                double cap;
                if(side){
                    cap=Soft((11-dy-.32*dx)/17)*Soft((21-dx)/12);
                    cap=Math.Max(cap,Soft((-100-dx)/42)*Soft((90-dy+Math.Sin(.065*x)*6)/22));
                } else {
                    double blaze=Soft((Math.Abs(dx)-Math.Max(0,dy*.40+20)+4)/8);
                    cap=Soft((15-dy-Square(dx/90)*6)/11)*Math.Max(blaze,Soft((-dy-56)/9));
                    if(f==12)cap=Math.Max(cap,Soft((x-146)/23.0)*Soft((259-y)/22.0));
                    if(f==13||f==14)cap=Math.Max(cap,Soft((x-199)/14.0)*Soft((232-y)/21.0));
                }
                mask=cap;
            }
            else if(pattern=="point")
            {
                double face=side?Square((dx+3)/65)+Square((dy+1)/57):Square(dx/92)+Square((dy+12)/62);
                mask=Math.Max(stripe,Soft(1.23-face));
                if(f!=13&&f!=14)mask=Math.Max(mask,.72*Soft((y-(side?236:249))/33.0));
            }
            else if(pattern=="solid")mask=0;
            double tailAmount=tailZone*(pattern=="classic"?stripe:1);
            if(pattern=="tuxedo" && f==11)
                mask*=Soft((Math.Sqrt(Square(x-217)+Square(y-182))-20)/6.0);
            RGB target=RGB.Mix(RGB.Mix(fur,mark,mask),tail,tailAmount);
            // Retain the original fur light and shadow without washing out dark fur.
            double lightness=Clamp((.45*r+.45*g+.10*b-41)/(197-66*stripe));
            double shade=.12+.88*lightness;
            double glint=Soft((g-220)/29)*Math.Min(1,(r-203)/42);
            double lift=glint*(1-(target.R+target.G+target.B)/765)*35;
            px[i]=Channel(b+(target.B*shade+lift-b)*tint);
            px[i+1]=Channel(g+(target.G*shade+lift-g)*tint);
            px[i+2]=Channel(r+(target.R*shade+lift-r)*tint);
        }
    }
}
