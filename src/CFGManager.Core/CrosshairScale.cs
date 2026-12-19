namespace CFGManager.Core;

public readonly record struct CrosshairScale(double X,double Y,double Length,double Thickness,double Gap)
{
    public static CrosshairScale Compute(int desktopWidth,int desktopHeight,int gameWidth,int gameHeight,bool stretch,
        double referenceHeight,double length,double thickness,double gap,bool oldLength=false,bool oldThickness=false,bool oldGap=false)
    {
        if(Math.Min(Math.Min(desktopWidth,desktopHeight),Math.Min(gameWidth,gameHeight))<=0)
            throw new ArgumentOutOfRangeException(nameof(gameWidth));
        double x=(double)desktopWidth/gameWidth,y=(double)desktopHeight/gameHeight;
        if(!stretch)x=y=Math.Min(x,y);
        double scale=gameHeight/(referenceHeight>=240?referenceHeight:gameHeight);
        double Pixel(double n)=>Math.Round(n,MidpointRounding.AwayFromZero);
        var w=Math.Max(1,Pixel(thickness*(oldThickness?gameHeight/480d:scale)));
        var l=Math.Max(0,Pixel(length*(oldLength?gameHeight/480d:scale)));
        var g=oldGap?Math.Max(0,Math.Truncate(4+gap)+Math.Ceiling(w/2)):Pixel(gap*scale);
        return new(x,y,l,w,g);
    }

    public (double X,double Y) Transform(double dpiX,double dpiY,int zoom)=>(X*zoom/dpiX,Y*zoom/dpiY);
}
