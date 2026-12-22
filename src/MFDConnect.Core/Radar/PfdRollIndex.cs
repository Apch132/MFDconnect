namespace MFDConnect.Core.Radar;

/// <summary>Visual geometry of the civil attitude indicator's bank pointer.</summary>
public static class PfdRollIndex
{
    // Same rotation as the horizon/ladder in FlightInstruments. Stop at
    // +/-60 degrees, the ends of the fixed, graduated bank scale.
    public static ((double X,double Y) Left,(double X,double Y) Tip,(double X,double Y) Right) Triangle(double bank)
    {
        var (s,c)=Math.SinCos(-Math.Clamp(bank,-60,60)*Math.PI/180);
        (double X,double Y) Rotate(double x,double y) =>
            (384+x*c-y*s,288+x*s+y*c);
        return (Rotate(-9,-164),Rotate(0,-183),Rotate(9,-164));
    }
}
