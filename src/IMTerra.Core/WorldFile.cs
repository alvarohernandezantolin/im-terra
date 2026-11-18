using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>
    /// Fichero de mundo (.jgw, .tfw, .pgw, .wld ...). Transformación afín de píxel a terreno
    /// referida al CENTRO del píxel: X = A*col + B*row + C ; Y = D*col + E*row + F.
    /// </summary>
    public sealed class WorldFile
    {
        public double A, B, C, D, E, F;

        public static string[] CandidatePaths(string imagePath)
        {
            string dir = Path.GetDirectoryName(imagePath) ?? "";
            string name = Path.GetFileNameWithoutExtension(imagePath);
            string ext = Path.GetExtension(imagePath).TrimStart('.').ToLowerInvariant();
            string shortExt = ext.Length >= 3 ? "" + ext[0] + ext[ext.Length - 1] + "w" : ext + "w";
            string twoExt = ext.Length >= 2 ? ext.Substring(0, 2) + "w" : shortExt; // jpg -> jpw
            var list = new List<string>
            {
                Path.Combine(dir, name + "." + shortExt),      // tfw, jgw, pgw, gfw, bpw, j2w, sdw, eww
                Path.Combine(dir, name + "." + ext + "w"),     // tifw, jpgw, pngw
                Path.Combine(dir, name + "." + shortExt + "x"),// tfwx (ESRI)
                Path.Combine(dir, name + "." + twoExt),        // jpw
                Path.Combine(dir, name + ".wld"),
                imagePath + ".wld",
                Path.Combine(dir, name + ".w"),
            };
            return list.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        /// <summary>
        /// Comprobaciones previas, como GeoRefImg: avisos de ficheros "sospechosos" (píxel no cuadrado más allá de la
        /// tolerancia relativa, imagen volteada, tamaño de píxel absurdo). El giro es válido (ver <see cref="RotationDeg"/>). Los que empiezan por "!" son errores:
        /// con ellos no se puede situar la imagen.
        /// </summary>
        public List<string> Check(double tol)
        {
            var res = new List<string>();
            var ci = CultureInfo.InvariantCulture;
            foreach (double v in new[] { A, B, C, D, E, F })
                if (double.IsNaN(v) || double.IsInfinity(v)) { res.Add("! valores no numéricos"); return res; }
            double det = A * E - B * D;
            if (Math.Abs(det) < 1e-24) { res.Add("! transformación degenerada (tamaño de píxel nulo)"); return res; }
            double sx = Math.Sqrt(A * A + D * D), sy = Math.Sqrt(B * B + E * E);
            if (sx > 1e5 || sy > 1e5 || sx < 1e-9 || sy < 1e-9) res.Add("tamaño de píxel fuera de lo normal (" + sx.ToString("G4", ci) + " x " + sy.ToString("G4", ci) + ")");
            if (Math.Abs(sx - sy) > tol * Math.Max(sx, sy)) res.Add("píxel no cuadrado (" + sx.ToString("G6", ci) + " x " + sy.ToString("G6", ci) + ")");
            if (det > 0) res.Add("imagen volteada (eje Y de la imagen hacia arriba)");
            return res;
        }

        /// <summary>Giro de la imagen en grados (0 en el caso habitual, sin términos de rotación).</summary>
        public double RotationDeg => Math.Atan2(D, A) * 180 / Math.PI;

        /// <summary>Extensión habitual del fichero de mundo para una imagen (jpg→jgw, tif→tfw...).</summary>
        public static string DefaultPath(string imagePath)
        {
            return CandidatePaths(imagePath)[0];
        }

        public static WorldFile TryFind(string imagePath, out string worldPath)
        {
            foreach (var p in CandidatePaths(imagePath))
            {
                if (File.Exists(p))
                {
                    worldPath = p;
                    return Read(p);
                }
            }
            worldPath = null;
            return null;
        }

        public static WorldFile Read(string path)
        {
            var v = new double[6];
            int n = 0;
            foreach (var line in File.ReadAllLines(path))
            {
                var s = line.Trim();
                if (s.Length == 0) continue;
                if (!GeomUtil.TryParseDouble(s, s.Contains(",") && !s.Contains("."), out v[n]))
                    throw new InvalidDataException("Fichero de mundo no válido: " + path);
                if (++n == 6) break;
            }
            if (n < 6) throw new InvalidDataException("Fichero de mundo incompleto: " + path);
            return new WorldFile { A = v[0], D = v[1], B = v[2], E = v[3], C = v[4], F = v[5] };
        }

        public void Write(string path)
        {
            var ci = CultureInfo.InvariantCulture;
            File.WriteAllLines(path, new[]
            {
                A.ToString("R", ci), D.ToString("R", ci), B.ToString("R", ci),
                E.ToString("R", ci), C.ToString("R", ci), F.ToString("R", ci)
            });
        }

        /// <summary>
        /// Esquina inferior izquierda de la imagen y vectores de anchura (u) y altura (v) completas,
        /// tal como los usa la entidad imagen de AutoCAD.
        /// </summary>
        public void ToImageFrame(int width, int height, out XYZ origin, out XYZ u, out XYZ v)
        {
            double col = -0.5, row = height - 0.5;
            origin = new XYZ(A * col + B * row + C, D * col + E * row + F, 0);
            u = new XYZ(A * width, D * width, 0);
            v = new XYZ(-B * height, -E * height, 0);
        }

        public static WorldFile FromImageFrame(int width, int height, XYZ origin, XYZ u, XYZ v)
        {
            var w = new WorldFile
            {
                A = u.X / width, D = u.Y / width,
                B = -v.X / height, E = -v.Y / height,
            };
            // Centro del píxel superior izquierdo
            double col = -0.5, row = height - 0.5;
            w.C = origin.X - (w.A * col + w.B * row);
            w.F = origin.Y - (w.D * col + w.E * row);
            return w;
        }
    }
}
