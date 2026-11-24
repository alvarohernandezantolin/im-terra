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

        static TraProfile MakeProf(double pk, params double[] dz)
        {
            var p = new TraProfile { Pk = pk };
            for (int i = 0; i < dz.Length; i += 2) p.Points.Add(new TraPoint { Offset = dz[i], Elevation = dz[i + 1], Layer = "REF" });
            return p;
        }

        /// <summary>T2.2 (RF-4): propiedades y límites de Interpolar cortes.</summary>
        static void TestConvInterpolateLimits()
        {
            var doc = new TraDocument();
            doc.Profiles.Add(MakeProf(0, -2, 10, 0, 10, 2, 10));
            doc.Profiles.Add(MakeProf(10, -2, 12, 0, 12, 2, 12));
            // un PK que ya existe no cambia el corte; los originales quedan intactos
            var same = CrossInterpolate.Apply(doc, new CutInterpolateOptions { PkStart = 0, PkEnd = 10, Interval = 10 });
            Check(same.Profiles.Count == 2 && same.Profiles[0].Points.Count == 3 && same.Profiles[1].Points[0].Elevation == 12, "PK existentes no cambian");
            // dos perfiles paralelos: sin cruces, 6 vértices − 1 (el último) y cota a la mitad
            var mid = CrossInterpolate.Apply(doc, new CutInterpolateOptions { Distances = new List<double> { 5 } });
            var m = mid.Profiles[1];
            Check(mid.Profiles.Count == 3 && m.Pk == 5 && m.Points.Count == 5 && m.Points.All(t => Math.Abs(t.Elevation - 11) < 1e-9 && t.Layer == "Interpolado"), "corte entre dos paralelos");
            // los originales no se tocan
            Check(doc.Profiles.Count == 2 && doc.Profiles[0].Points.Count == 3, "el documento de entrada no cambia");
            // PK fuera de rango: se ignora
            var outr = CrossInterpolate.Apply(doc, new CutInterpolateOptions { Distances = new List<double> { 20, -5 } });
            Check(outr.Profiles.Count == 2, "PK fuera de rango");
            // un solo corte: no hay vecinos
            var one = new TraDocument(); one.Profiles.Add(MakeProf(0, 0, 1, 1, 1));
            Check(CrossInterpolate.Apply(one, new CutInterpolateOptions { Interval = 1 }).Profiles.Count == 1, "un solo corte");
            // cruce: dos perfiles que se cortan añaden el cruce dos veces
            var x = new TraDocument(); x.Profiles.Add(MakeProf(0, -2, 0, 2, 4)); x.Profiles.Add(MakeProf(10, -2, 4, 2, 0));
            var xr = CrossInterpolate.Apply(x, new CutInterpolateOptions { Distances = new List<double> { 5 } }).Profiles[1];
            Check(xr.Points.Count == 5 && xr.Points.Count(t => Math.Abs(t.Offset) < 1e-9) == 2, "el cruce se añade dos veces: " + xr.Points.Count);
            Check(Throws(() => CrossInterpolate.Apply(new TraDocument(), new CutInterpolateOptions())), "documento vacío");
            Check(Throws(() => CrossInterpolate.Apply(doc, new CutInterpolateOptions { Interval = -1 })), "intervalo negativo");
        }
    }
}
