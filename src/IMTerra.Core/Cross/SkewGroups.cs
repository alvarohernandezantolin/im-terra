using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Un grupo de cortes esviados: PK inicial, PK final, intervalo y esviaje (gon) (spec 037a, RF-2). Esqueleto de T2.1.</summary>
    public sealed class SkewGroup
    {
        public double PkStart, PkEnd, Interval, Skew;
        public SkewGroup() { }
        public SkewGroup(double pkStart, double pkEnd, double interval, double skew) { PkStart = pkStart; PkEnd = pkEnd; Interval = interval; Skew = skew; }
    }

    /// <summary>Un corte esviado pedido: PK y esviaje.</summary>
    public sealed class SkewCut
    {
        public double Pk, Skew;
    }

    public static class SkewGroups
    {
        public static string Validate(IList<SkewGroup> groups) { throw new NotImplementedException(); }
        public static List<SkewCut> Expand(IList<SkewGroup> groups) { throw new NotImplementedException(); }
    }

    /// <summary>Lista de PK esviados <c>.TED</c> de el programa de referencia (Leer/Grabar del cuadro de Obtener Perfiles Esviados; §48.1).</summary>
    public static class TedFile
    {
        public static List<SkewGroup> Read(string path) { throw new NotImplementedException(); }
        public static List<SkewGroup> Parse(string text, string fileName) { throw new NotImplementedException(); }
        public static string ToText(IList<SkewGroup> groups) { throw new NotImplementedException(); }
        public static void Write(IList<SkewGroup> groups, string path, bool overwrite) { throw new NotImplementedException(); }
    }
}
