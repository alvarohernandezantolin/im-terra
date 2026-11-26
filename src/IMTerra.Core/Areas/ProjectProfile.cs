using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Tipo de tramo de un perfil de proyecto (spec 038, RF-1).</summary>
    public enum StretchKind { Lane, Shoulder, Verge, FirmFace, Ditch, CutSlope, FillSlope, Wall }

    /// <summary>Vértice del perfil de proyecto: desplazamiento al eje (negativo a la izquierda) y cota de la rasante y de la subrasante (iguales fuera de la plataforma).</summary>
    public sealed class ProfileVertex
    {
        public double X, ZTop, ZBottom;
        public ProfileVertex() { }
        public ProfileVertex(double x, double zTop, double zBottom) { X = x; ZTop = zTop; ZBottom = zBottom; }
    }

    /// <summary>
    /// Perfil de proyecto de un PK (spec 038, RF-1): los vértices de la sección de izquierda a derecha, con la cota de la rasante y de la subrasante, el tipo de cada tramo
    /// y el terreno. Es la entrada de todas las mediciones de áreas; se construye desde el solver de secciones o desde polilíneas ya calculadas.
    /// </summary>
    public sealed class ProjectProfile
    {
        public double Pk;
        /// <summary>Vértices de izquierda a derecha; <c>Kinds[i]</c> es el tipo del tramo entre <c>Vertices[i]</c> y <c>Vertices[i+1]</c>.</summary>
        public readonly List<ProfileVertex> Vertices = new List<ProfileVertex>();
        public readonly List<StretchKind> Kinds = new List<StretchKind>();
        /// <summary>Terreno (desplazamiento al eje, cota) de izquierda a derecha.</summary>
        public readonly List<TraPoint> Terrain = new List<TraPoint>();
        /// <summary>Altura del muro de cada lado (m); 0 = sin muro.</summary>
        public double WallLeft, WallRight;

        public int StretchCount { get { return Kinds.Count; } }

        /// <summary>Anchura en planta de toda la polilínea de proyecto (de la cuneta o el talud de un lado al del otro).</summary>
        public double PlanWidth { get { return Vertices.Count < 2 ? 0 : Vertices[Vertices.Count - 1].X - Vertices[0].X; } }

        /// <summary>Cota del vértice según el nivel: rasante (<paramref name="top"/>) o subrasante.</summary>
        public double Z(int i, bool top) { return top ? Vertices[i].ZTop : Vertices[i].ZBottom; }

        /// <summary>Polilínea (desplazamiento, cota) a la rasante o a la subrasante.</summary>
        public List<double[]> Polyline(bool top)
        {
            return Vertices.Select(v => new[] { v.X, top ? v.ZTop : v.ZBottom }).ToList();
        }

        /// <summary>Terreno como polilínea (desplazamiento, cota) ordenada.</summary>
        public List<double[]> TerrainLine()
        {
            var l = Terrain.Select(p => new[] { p.Offset, p.Elevation }).ToList();
            l.Sort((a, b) => a[0].CompareTo(b[0]));
            return l;
        }

        /// <summary>
        /// Perfil a partir de las dos polilíneas de la sección (rasante y subrasante, con los mismos desplazamientos y de izquierda a derecha), como las dibuja el programa de referencia.
        /// Clasificación: tramo con los dos extremos sobre la subrasante = plataforma (carril); con un solo extremo = cara de firme; los <paramref name="ditchLeft"/> y
        /// <paramref name="ditchRight"/> tramos siguientes al pie de firme hacia fuera = cuneta; el resto = talud (de desmonte si sube hacia fuera, de terraplén si baja).
        /// </summary>
        public static ProjectProfile FromPolylines(double pk, IList<double[]> grade, IList<double[]> subgrade, IList<double[]> terrain, int ditchLeft, int ditchRight)
        {
            if (grade == null || subgrade == null || grade.Count != subgrade.Count || grade.Count < 2) throw new ArgumentException("Las polilíneas de rasante y de subrasante deben tener los mismos vértices.");
            var p = new ProjectProfile { Pk = pk };
            for (int i = 0; i < grade.Count; i++)
            {
                if (Math.Abs(grade[i][0] - subgrade[i][0]) > 1e-9) throw new ArgumentException("Las polilíneas de rasante y de subrasante deben tener los mismos desplazamientos.");
                p.Vertices.Add(new ProfileVertex(grade[i][0], grade[i][1], subgrade[i][1]));
            }
            if (terrain != null) foreach (var t in terrain) p.Terrain.Add(new TraPoint { Offset = t[0], Elevation = t[1] });
            int n = p.Vertices.Count;
            Func<int, bool> onPlatform = i => Math.Abs(p.Vertices[i].ZTop - p.Vertices[i].ZBottom) > 1e-6;
            var firstPlat = Enumerable.Range(0, n).Where(onPlatform).DefaultIfEmpty(-1).First();
            var lastPlat = Enumerable.Range(0, n).Where(onPlatform).DefaultIfEmpty(-1).Last();
            if (firstPlat < 0) throw new ArgumentException("El perfil no tiene plataforma (rasante y subrasante coinciden).");
            for (int i = 0; i < n - 1; i++)
            {
                bool a = onPlatform(i), b = onPlatform(i + 1);
                StretchKind k;
                if (a && b) k = StretchKind.Lane;
                else if (a || b) k = StretchKind.FirmFace;
                else
                {
                    bool left = i + 1 <= firstPlat;
                    int pie = left ? firstPlat - 1 : lastPlat + 1; // vértice del pie de firme
                    int ord = left ? pie - (i + 1) : i - pie;     // 0 = primer tramo desde el pie hacia fuera
                    int nd = left ? ditchLeft : ditchRight;
                    if (ord < nd) k = StretchKind.Ditch;
                    else
                    {
                        double dz = p.Vertices[i + 1].ZTop - p.Vertices[i].ZTop;
                        double outward = left ? -dz : dz; // cota que gana al alejarse del eje
                        k = outward > 0 ? StretchKind.CutSlope : StretchKind.FillSlope;
                    }
                }
                p.Kinds.Add(k);
            }
            return p;
        }

        /// <summary>
        /// Perfil de un PK desde el solver de secciones: se resuelve a la rasante y a la subrasante y se combinan los puntos (mismos desplazamientos).
        /// </summary>
        public static ProjectProfile FromSection(TypicalSection section, double pk, double z0, double leftPercent, double rightPercent, double leftWidening, double rightWidening, IList<TraPoint> terrain)
        {
            var top = SectionSolver.Solve(section, pk, z0, leftPercent, rightPercent, leftWidening, rightWidening, terrain, false);
            var bot = SectionSolver.Solve(section, pk, z0, leftPercent, rightPercent, leftWidening, rightWidening, terrain, true);
            var p = new ProjectProfile { Pk = pk, WallLeft = section.WallLeft, WallRight = section.WallRight };
            if (top.Points.Count != bot.Points.Count) throw new InvalidOperationException("La sección a la rasante y a la subrasante no tienen los mismos puntos.");
            for (int i = 0; i < top.Points.Count; i++)
            {
                double zb = bot.Points[i].Elevation, zt = top.Points[i].Elevation;
                if (!IsPlatformCode(top.Points[i].Code)) zb = zt; // fuera de la plataforma el perfil es único
                p.Vertices.Add(new ProfileVertex(top.Points[i].Offset, zt, zb));
            }
            for (int i = 0; i < top.Points.Count - 1; i++)
            {
                var a = top.Points[i]; var b = top.Points[i + 1];
                bool rightSide = a.Offset >= -1e-9; // el tramo que acaba en el eje es del lado izquierdo
                StretchKind k;
                string c = (rightSide ? b.Code : a.Code) ?? ""; // el código del extremo exterior da el tipo de tramo
                if (c == "30") k = StretchKind.Lane;
                else if (c == "45") k = StretchKind.Shoulder;
                else if (c == "48") k = StretchKind.Verge;
                else if (c.StartsWith("80")) k = StretchKind.FirmFace;
                else if (c == "150") k = StretchKind.Ditch;
                else if (c == "139") k = StretchKind.CutSlope;
                else if (c == "119") k = StretchKind.FillSlope;
                else
                {
                    double dz = b.Elevation - a.Elevation;
                    k = (rightSide ? dz : -dz) > 0 ? StretchKind.CutSlope : StretchKind.FillSlope;
                }
                p.Kinds.Add(k);
            }
            if (terrain != null) foreach (var t in terrain) p.Terrain.Add(t);
            return p;
        }

        static bool IsPlatformCode(string code) { return code == "30" || code == "45" || code == "48" || code == "0"; }
    }
}
