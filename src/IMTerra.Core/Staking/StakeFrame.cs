using System;

namespace IMTerra.Core
{
    /// <summary>Método de replanteo: polar (solo la estación), bisección según coordenadas y bisección por cero recíproco [REF cap. 16 p. 491-494, APP §57].</summary>
    public enum StakeMethod { Polar, Bisection, ZeroReciprocal }

    /// <summary>Lectura de un punto desde la estación (1) y, en bisección, desde la referencia (2): azimut en gon y distancia en metros.</summary>
    public sealed class StakeReading
    {
        public double Az1, Dist1;
        /// <summary>NaN en el método polar.</summary>
        public double Az2 = double.NaN, Dist2 = double.NaN;
    }

    /// <summary>
    /// Bases y método con los que se replantea (spec 027a, RF-4). La estación es la base 1 y la referencia la base 2.
    /// <list type="bullet">
    /// <item><b>Polar:</b> azimut y distancia de la estación al punto.</item>
    /// <item><b>Bisección según coordenadas:</b> los de la estación y los de la referencia, cada uno al punto (azimut absoluto desde el norte).</item>
    /// <item><b>Cero recíproco:</b> el azimut de la estación se mide desde la dirección a la referencia (<c>az(E→P) − az(E→R)</c>) y el de la referencia desde la dirección a la estación (<c>az(R→P) − az(R→E)</c>), ambos módulo 400; <see cref="ZeroReading"/> (<c>C.H</c>) es <c>400 − az(E→R)</c>.</item>
    /// </list>
    /// </summary>
    public sealed class StakeFrame
    {
        public StakeBase Station { get; private set; }
        public StakeBase Reference { get; private set; }
        public StakeMethod Method { get; private set; }
        /// <summary>Azimut (gon) y distancia (m) de la estación a la referencia; NaN si no hay referencia o coincide con la estación.</summary>
        public double HeaderAzimuth { get; private set; }
        public double HeaderDistance { get; private set; }
        /// <summary>Lectura del círculo horizontal que apunta al norte cuando la referencia está a cero (<c>C.H</c>); NaN si no hay cabecera.</summary>
        public double ZeroReading { get { return double.IsNaN(HeaderAzimuth) ? double.NaN : Staking.Normalize(400 - HeaderAzimuth); } }
        /// <summary>Aviso (por ejemplo, referencia en la estación en el método polar) o null.</summary>
        public string Warning { get; private set; }
        /// <summary>Hay segunda pareja de azimut y distancia (bisección).</summary>
        public bool HasSecond { get { return Method != StakeMethod.Polar; } }

        StakeFrame() { }

        public static StakeFrame Create(StakeBase station, StakeBase reference, StakeMethod method)
        {
            if (station == null) throw new ArgumentException("Indique la base estación.");
            var f = new StakeFrame { Station = station, Reference = reference, Method = method, HeaderAzimuth = double.NaN, HeaderDistance = double.NaN };
            if (method != StakeMethod.Polar && reference == null) throw new ArgumentException("La bisección necesita la base de referencia.");
            if (reference != null)
            {
                double d = Staking.Distance(station.X, station.Y, reference.X, reference.Y);
                if (d < 1e-6)
                {
                    if (method != StakeMethod.Polar) throw new InvalidOperationException("La estación «" + station.Name + "» y la referencia «" + reference.Name + "» están en el mismo punto: no se puede orientar.");
                    f.Warning = "La referencia «" + reference.Name + "» coincide con la estación: no se da su azimut.";
                }
                else
                {
                    f.HeaderAzimuth = Staking.Azimuth(station.X, station.Y, reference.X, reference.Y);
                    f.HeaderDistance = d;
                }
            }
            return f;
        }

        /// <summary>Azimut y distancia del punto (x, y) según el método.</summary>
        public StakeReading Read(double x, double y)
        {
            var r = new StakeReading { Dist1 = Staking.Distance(Station.X, Station.Y, x, y) };
            double a1 = Staking.Azimuth(Station.X, Station.Y, x, y);
            if (Method == StakeMethod.Polar) { r.Az1 = a1; return r; }
            double a2 = Staking.Azimuth(Reference.X, Reference.Y, x, y);
            r.Dist2 = Staking.Distance(Reference.X, Reference.Y, x, y);
            if (Method == StakeMethod.Bisection) { r.Az1 = a1; r.Az2 = a2; return r; }
            double toRef = HeaderAzimuth;
            double toSt = Staking.Normalize(toRef + 200);
            r.Az1 = Staking.Normalize(a1 - toRef);
            r.Az2 = Staking.Normalize(a2 - toSt);
            return r;
        }
    }
}
