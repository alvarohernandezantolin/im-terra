using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Marco de un perfil dibujado: pasa de (PK, cota) a coordenadas del dibujo y al revés (spec 006c, RF-7).
    /// x = OriginX + (PK − Pk0); y = OriginY + (cota − Datum)·Exaggeration.</summary>
    public sealed class ProfileFrame
    {
        public double OriginX, OriginY, Datum, Pk0, Exaggeration = 1;

        public void ToDrawing(double pk, double z, out double x, out double y)
        {
            x = OriginX + (pk - Pk0);
            y = OriginY + (z - Datum) * Exaggeration;
        }

        public void FromDrawing(double x, double y, out double pk, out double z)
        {
            pk = Pk0 + (x - OriginX);
            z = Datum + (y - OriginY) / Exaggeration;
        }

        public bool IsValid { get { return Exaggeration > 0 && !double.IsNaN(OriginX + OriginY + Datum + Pk0 + Exaggeration); } }
    }

    /// <summary>Construcción de rasantes (spec 006c, RF-7).</summary>
    public static class GradeBuild
    {
        /// <summary>Rasante desde vértices PK/cota. Con <paramref name="defaultKv"/> &gt; 0 pone un acuerdo (parabólico o circular, según
        /// <paramref name="circular"/>, con ese Kv o radio) en cada vértice interior con cambio de pendiente. Con <paramref name="automatic"/>
        /// el parámetro se reduce al máximo que no solapa con los vecinos (mitad de cada tramo interior; el tramo completo junto a un extremo);
        /// con defaultKv = 0 y automatic se usa ese máximo.</summary>
        public static GradeLine FromVertices(IList<double> pk, IList<double> elevation, double defaultKv, bool circular, bool automatic)
        {
            if (pk == null || elevation == null || pk.Count != elevation.Count) throw new ArgumentException("Las listas de PK y cota deben tener la misma longitud");
            if (pk.Count < 2) throw new ArgumentException("La rasante necesita al menos dos vértices");
            var g = new GradeLine();
            for (int i = 0; i < pk.Count; i++)
            {
                if (i > 0 && pk[i] <= pk[i - 1]) throw new ArgumentException("Los PK deben ser crecientes (fallo en el vértice " + (i + 1) + ")");
                g.Vertices.Add(new GradeVertex(pk[i], elevation[i]));
            }
            if (defaultKv > 0 || automatic)
                for (int i = 1; i < g.Vertices.Count - 1; i++)
                {
                    double g1 = g.SlopeIn(i), g2 = g.SlopeOut(i);
                    if (Math.Abs(g2 - g1) < 1e-12) continue;
                    var v = g.Vertices[i];
                    double p = defaultKv;
                    if (automatic)
                    {
                        double dPrev = v.Pk - g.Vertices[i - 1].Pk, dNext = g.Vertices[i + 1].Pk - v.Pk;
                        double tMax = Math.Min(i - 1 >= 1 ? dPrev / 2 : dPrev, i + 1 <= g.Vertices.Count - 2 ? dNext / 2 : dNext);
                        double pMax = circular ? GradeCurves.RadiusFromTangent(tMax, g1, g2) : GradeCurves.KvFromTangent(tMax, g1, g2);
                        p = p > 0 ? Math.Min(p, pMax) : pMax;
                    }
                    if (p <= 0) continue;
                    v.Curve = circular ? GradeCurve.Circular : GradeCurve.Parabolic;
                    v.Parameter = p;
                }
            for (int i = 0; i < g.Vertices.Count; i++) GradeCurves.Refresh(g, i);
            return g;
        }

        /// <summary>Rasante que copia el terreno (<em>Copiar terreno a rasante</em>): un vértice por punto del perfil con cota válida,
        /// PK = <paramref name="pk0"/> + distancia, con un desplazamiento de cota. Los PK repetidos se saltan.</summary>
        public static GradeLine FromTerrain(IList<ProfilePoint> terrain, double pk0, double elevationOffset)
        {
            var g = new GradeLine();
            foreach (var p in terrain)
            {
                if (double.IsNaN(p.Z) || double.IsNaN(p.Dist)) continue;
                double pk = pk0 + p.Dist;
                if (g.Vertices.Count > 0 && pk <= g.Vertices[g.Vertices.Count - 1].Pk) continue;
                g.Vertices.Add(new GradeVertex(pk, p.Z + elevationOffset));
            }
            if (g.Vertices.Count < 2) throw new ArgumentException("El terreno tiene menos de dos puntos con cota");
            return g;
        }

        /// <summary>Rasante desde puntos de un perfil dibujado (coordenadas del dibujo), con el marco del perfil.</summary>
        public static GradeLine FromDrawingPoints(IList<double> x, IList<double> y, ProfileFrame frame, double defaultKv, bool circular, bool automatic)
        {
            if (!frame.IsValid) throw new ArgumentException("El marco del perfil no es válido");
            var pk = new List<double>(); var z = new List<double>();
            for (int i = 0; i < x.Count; i++)
            {
                double a, b;
                frame.FromDrawing(x[i], y[i], out a, out b);
                pk.Add(a); z.Add(b);
            }
            return FromVertices(pk, z, defaultKv, circular, automatic);
        }
    }
}
