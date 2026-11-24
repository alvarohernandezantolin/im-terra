using System;
using System.Collections.Generic;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Casos límite y propiedades de crear transversales (spec 034c); sin ficheros de el programa de referencia.</summary>
    static partial class Program
    {
        static LonDocument MakeLon(params double[] pkz)
        {
            var l = new LonDocument();
            for (int i = 0; i < pkz.Length; i += 2) l.Points.Add(new LonPoint { Pk = pkz[i], Elevation = pkz[i + 1] });
            return l;
        }


        /// <summary>T1.2 (RF-1): límites y propiedades de Convertir Longitudinal.</summary>
        static void TestConvLonLimits()
        {
            var lon = MakeLon(0, 100, 50, 110);
            // cota constante y pendientes 0: cortes horizontales
            var flat = CrossFromLon.Convert(MakeLon(0, 100, 30, 100), new LonConvOptions { PkInterval = 10, VertexInterval = 2, LeftWidth = 6, RightWidth = 6 });
            Check(flat.Profiles.Count == 4 && flat.Profiles.All(p => p.Points.All(t => t.Elevation == 100)), "cota constante: cortes horizontales");
            // anchura 0 a un lado: solo eje y el otro lado
            var one = CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 25, VertexInterval = 1, LeftWidth = 0, RightWidth = 2 });
            Check(one.Profiles.Count == 3 && one.Profiles[0].Points.Count == 3 && one.Profiles[0].Points[0].Offset == 0 && one.Profiles[0].Points[0].Layer == "Eje", "anchura izquierda 0: eje y derecha");
            // pendiente +-100 %
            var steep = CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 0, Singular = true, VertexInterval = 5, LeftWidth = 10, RightWidth = 10, LeftSlope = 100, RightSlope = -100 });
            Check(steep.Profiles[0].Points[0].Elevation == 110 && steep.Profiles[0].Points.Last().Elevation == 90, "pendiente ±100 %");
            // un vértice
            var single = CrossFromLon.Convert(MakeLon(5, 200), new LonConvOptions { PkInterval = 10, VertexInterval = 5, LeftWidth = 5, RightWidth = 5 });
            Check(single.Profiles.Count == 1 && single.Profiles[0].Pk == 5 && single.Profiles[0].Points.Count == 3, "longitudinal de un vértice");
            // PK exacto del intervalo sobre un vértice no se repite
            var dup = CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 50, VertexInterval = 5, LeftWidth = 5, RightWidth = 5 });
            Check(dup.Profiles.Select(p => p.Pk).SequenceEqual(new[] { 0.0, 50.0 }), "PK sin repetidos: " + string.Join(",", dup.Profiles.Select(p => p.Pk)));
            // errores
            Check(Throws(() => CrossFromLon.Convert(new LonDocument(), new LonConvOptions())), "longitudinal vacío");
            Check(Throws(() => CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = -1 })), "intervalo negativo");
            Check(Throws(() => CrossFromLon.Convert(lon, new LonConvOptions { LeftSlope = 150 })), "pendiente > 100 %");
            Check(Throws(() => CrossFromLon.Convert(lon, new LonConvOptions { PkInterval = 0, Singular = false })), "sin PK");
            // rendimiento: 5 000 PK
            var big = new LonDocument(); for (int i = 0; i <= 5000; i++) big.Points.Add(new LonPoint { Pk = i, Elevation = 100 + i * 0.01 });
            var sw = System.Diagnostics.Stopwatch.StartNew();
            var r = CrossFromLon.Convert(big, new LonConvOptions { PkInterval = 0, VertexInterval = 1, LeftWidth = 30, RightWidth = 30 });
            Check(r.Profiles.Count == 5001 && sw.ElapsedMilliseconds < 2000, "5 000 PK en " + sw.ElapsedMilliseconds + " ms");
        }
    }
}
