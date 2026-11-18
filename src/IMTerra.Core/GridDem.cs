using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Malla regular de cotas (MDE). Los valores se guardan por filas empezando por la fila superior (norte).
    /// Celdas sin dato = NaN. Interpolación bilineal entre centros de celda.
    /// </summary>
    public sealed class GridDem : ISurface
    {
        public int Cols, Rows;
        /// <summary>Esquina superior izquierda de la celda (0,0).</summary>
        public double X0, Y0;
        /// <summary>Tamaño de celda (positivos).</summary>
        public double Dx, Dy;
        public float[] Data;

        public string Name { get; set; }
        public string SourcePath { get; set; }
        public double MinZ { get; private set; }
        public double MaxZ { get; private set; }

        public Bounds2 Bounds => new Bounds2 { MinX = X0, MaxX = X0 + Cols * Dx, MinY = Y0 - Rows * Dy, MaxY = Y0 };

        public GridDem(int cols, int rows, double x0, double y0, double dx, double dy, float[] data)
        {
            Cols = cols; Rows = rows; X0 = x0; Y0 = y0; Dx = dx; Dy = dy; Data = data;
            UpdateStats();
        }

        public void UpdateStats()
        {
            double mn = double.MaxValue, mx = double.MinValue;
            foreach (float v in Data)
            {
                if (float.IsNaN(v)) continue;
                if (v < mn) mn = v;
                if (v > mx) mx = v;
            }
            MinZ = mn; MaxZ = mx;
        }

        public int ValidCount
        {
            get { int n = 0; foreach (float v in Data) if (!float.IsNaN(v)) n++; return n; }
        }

        public double CellX(int c) => X0 + (c + 0.5) * Dx;
        public double CellY(int r) => Y0 - (r + 0.5) * Dy;
        public float Get(int c, int r) => Data[r * Cols + c];

        public bool TryGetZ(double x, double y, out double z)
        {
            z = double.NaN;
            double fc = (x - X0) / Dx - 0.5;
            double fr = (Y0 - y) / Dy - 0.5;
            if (fc < -0.5 - 1e-9 || fr < -0.5 - 1e-9 || fc > Cols - 0.5 + 1e-9 || fr > Rows - 0.5 + 1e-9) return false;
            int c0 = (int)Math.Floor(fc), r0 = (int)Math.Floor(fr);
            double tx = fc - c0, ty = fr - r0;
            double sw = 0, sv = 0;
            Acc(c0, r0, (1 - tx) * (1 - ty), ref sw, ref sv);
            Acc(c0 + 1, r0, tx * (1 - ty), ref sw, ref sv);
            Acc(c0, r0 + 1, (1 - tx) * ty, ref sw, ref sv);
            Acc(c0 + 1, r0 + 1, tx * ty, ref sw, ref sv);
            if (sw < 0.25) return false; // mayoría de vecinos sin dato
            z = sv / sw;
            return true;
        }

        void Acc(int c, int r, double w, ref double sw, ref double sv)
        {
            if (c < 0) c = 0; else if (c >= Cols) c = Cols - 1;
            if (r < 0) r = 0; else if (r >= Rows) r = Rows - 1;
            float v = Data[r * Cols + c];
            if (float.IsNaN(v) || w <= 0) return;
            sw += w; sv += w * v;
        }

        public void AddBreaks(double x1, double y1, double x2, double y2, List<double> ts)
        {
            double dx = x2 - x1, dy = y2 - y1;
            if (Math.Abs(dx) > 1e-12)
            {
                double a = (Math.Min(x1, x2) - X0) / Dx - 0.5, b = (Math.Max(x1, x2) - X0) / Dx - 0.5;
                int i0 = (int)Math.Ceiling(a), i1 = (int)Math.Floor(b);
                if (i1 - i0 < 200000)
                    for (int i = i0; i <= i1; i++)
                    {
                        double t = (X0 + (i + 0.5) * Dx - x1) / dx;
                        if (t > 0 && t < 1) ts.Add(t);
                    }
            }
            if (Math.Abs(dy) > 1e-12)
            {
                double a = (Y0 - Math.Max(y1, y2)) / Dy - 0.5, b = (Y0 - Math.Min(y1, y2)) / Dy - 0.5;
                int i0 = (int)Math.Ceiling(a), i1 = (int)Math.Floor(b);
                if (i1 - i0 < 200000)
                    for (int i = i0; i <= i1; i++)
                    {
                        double t = (Y0 - (i + 0.5) * Dy - y1) / dy;
                        if (t > 0 && t < 1) ts.Add(t);
                    }
            }
        }

        public List<List<XYZ>> Contour(double level)
        {
            // Cada cuadrado entre 4 centros de celda se divide en 2 triángulos
            var segs = new List<long[]>();
            var pts = new Dictionary<long, XYZ>();
            long n = (long)Cols * Rows;
            for (int r = 0; r < Rows - 1; r++)
            {
                for (int c = 0; c < Cols - 1; c++)
                {
                    int a = r * Cols + c, b = a + 1, d = a + Cols, e = d + 1;
                    Tri(a, b, e, level, n, segs, pts);
                    Tri(a, e, d, level, n, segs, pts);
                }
            }
            return ContourChainer.Chain(segs, pts);
        }

        void Tri(int a, int b, int c, double level, long n, List<long[]> segs, Dictionary<long, XYZ> pts)
        {
            float za = Data[a], zb = Data[b], zc = Data[c];
            if (float.IsNaN(za) || float.IsNaN(zb) || float.IsNaN(zc)) return;
            bool ha = za >= level, hb = zb >= level, hc = zc >= level;
            if (ha == hb && hb == hc) return;
            long k1 = -1, k2 = -1;
            Cross(a, b, ha, hb, level, n, pts, ref k1, ref k2);
            Cross(b, c, hb, hc, level, n, pts, ref k1, ref k2);
            Cross(c, a, hc, ha, level, n, pts, ref k1, ref k2);
            if (k1 >= 0 && k2 >= 0) segs.Add(new[] { k1, k2 });
        }

        void Cross(int i, int j, bool hi, bool hj, double level, long n, Dictionary<long, XYZ> pts, ref long k1, ref long k2)
        {
            if (hi == hj) return;
            int a = Math.Min(i, j), b = Math.Max(i, j);
            long key = a * n + b;
            if (!pts.ContainsKey(key))
            {
                double za = Data[a], zb = Data[b];
                double t = (level - za) / (zb - za);
                double xa = CellX(a % Cols), ya = CellY(a / Cols);
                double xb = CellX(b % Cols), yb = CellY(b / Cols);
                pts[key] = new XYZ(xa + t * (xb - xa), ya + t * (yb - ya), level);
            }
            if (k1 < 0) k1 = key; else k2 = key;
        }

        public string Describe()
        {
            return string.Format(CultureInfo.InvariantCulture,
                "Malla '{0}': {1} x {2} celdas de {3:G6} x {4:G6} ({5} con dato)\n  {6}\n  Z[{7:F3} .. {8:F3}]",
                Name, Cols, Rows, Dx, Dy, ValidCount, Bounds, MinZ, MaxZ);
        }

        /// <summary>Remuestreo por paso entero (toma 1 de cada <paramref name="step"/> celdas).</summary>
        public GridDem Subsample(int step)
        {
            if (step <= 1) return this;
            int nc = (Cols + step - 1) / step, nr = (Rows + step - 1) / step;
            var d = new float[nc * nr];
            for (int r = 0; r < nr; r++)
                for (int c = 0; c < nc; c++)
                    d[r * nc + c] = Data[Math.Min(r * step, Rows - 1) * Cols + Math.Min(c * step, Cols - 1)];
            // El centro de la celda (0,0) se conserva
            double x0 = X0 + 0.5 * Dx - 0.5 * Dx * step;
            double y0 = Y0 - 0.5 * Dy + 0.5 * Dy * step;
            return new GridDem(nc, nr, x0, y0, Dx * step, Dy * step, d) { Name = Name, SourcePath = SourcePath };
        }

        // ------------------------------------------------------------------ Lectores

        public static GridDem Load(string path)
        {
            string ext = Path.GetExtension(path).ToLowerInvariant();
            GridDem g;
            switch (ext)
            {
                case ".asc": g = ReadAsc(path); break;
                case ".mde": g = ReadMde(path); break;
                case ".tif":
                case ".tiff": g = GeoTiff.ReadDem(path); break;
                default: throw new NotSupportedException("Formato de malla no soportado: " + ext);
            }
            g.Name = Path.GetFileNameWithoutExtension(path);
            g.SourcePath = path;
            return g;
        }

        /// <summary>ESRI ASCII Grid (.asc).</summary>
        public static GridDem ReadAsc(string path)
        {
            using (var sr = new StreamReader(path, Encoding.ASCII))
            {
                var tok = new Tokenizer(sr);
                int ncols = 0, nrows = 0;
                double xll = 0, yll = 0, cell = 0, nodata = -9999;
                bool xCenter = false, yCenter = false;
                string first = null;
                for (int i = 0; i < 8; i++)
                {
                    string k = tok.Next();
                    if (k == null) break;
                    if (k.Length > 0 && (char.IsDigit(k[0]) || k[0] == '-' || k[0] == '.')) { first = k; break; }
                    string v = tok.Next();
                    switch (k.ToLowerInvariant())
                    {
                        case "ncols": ncols = int.Parse(v, CultureInfo.InvariantCulture); break;
                        case "nrows": nrows = int.Parse(v, CultureInfo.InvariantCulture); break;
                        case "xllcorner": xll = P(v); break;
                        case "xllcenter": xll = P(v); xCenter = true; break;
                        case "yllcorner": yll = P(v); break;
                        case "yllcenter": yll = P(v); yCenter = true; break;
                        case "cellsize": cell = P(v); break;
                        case "nodata_value": nodata = P(v); break;
                    }
                }
                if (ncols <= 0 || nrows <= 0 || cell <= 0) throw new InvalidDataException("Cabecera ASC incompleta.");
                if (xCenter) xll -= cell / 2;
                if (yCenter) yll -= cell / 2;
                var data = new float[ncols * nrows];
                for (int i = 0; i < data.Length; i++)
                {
                    string s = i == 0 && first != null ? first : tok.Next();
                    if (s == null) throw new InvalidDataException("Fichero ASC truncado.");
                    double v = P(s);
                    data[i] = Math.Abs(v - nodata) < 1e-6 ? float.NaN : (float)v;
                }
                return new GridDem(ncols, nrows, xll, yll + nrows * cell, cell, cell, data);
            }
        }

        /// <summary>Malla binaria de el programa de referencia (.MDE, cabecera "MLB").</summary>
        public static GridDem ReadMde(string path)
        {
            using (var br = new BinaryReader(File.OpenRead(path)))
            {
                int hl = br.ReadInt32();
                var magic = Encoding.ASCII.GetString(br.ReadBytes(3));
                br.ReadByte();
                // "MLB" (REF 7.5) y "MLC" (versiones posteriores) comparten estructura
                if (magic != "MLB" && magic != "MLC") throw new InvalidDataException("No es una malla binaria de REF (MLB/MLC).");
                double x0 = br.ReadDouble(), y0 = br.ReadDouble();
                double dx = br.ReadDouble(), dy = br.ReadDouble();
                int nc = br.ReadInt32(), nr = br.ReadInt32();
                br.BaseStream.Position = hl;
                var raw = new float[nc * nr];
                var buf = br.ReadBytes(nc * nr * 4);
                Buffer.BlockCopy(buf, 0, raw, 0, buf.Length);
                // REF guarda las filas de sur a norte, con origen en la esquina inferior izquierda
                var data = new float[nc * nr];
                for (int r = 0; r < nr; r++)
                    for (int c = 0; c < nc; c++)
                    {
                        float v = raw[r * nc + c];
                        data[(nr - 1 - r) * nc + c] = (v < -1e9f || v > 1e9f) ? float.NaN : v;
                    }
                // MLB (REF 7.5): x0,y0 = centro de la celda inferior izquierda (verificado contra la .SUP de origen).
                // MLC: origen desplazado media celda; verificado celda a celda contra el GeoTIFF del que procede:
                //      borde izquierdo = x0, borde superior = y0 + (filas - 1) * dy.
                if (magic == "MLC")
                    return new GridDem(nc, nr, x0, y0 + (nr - 1) * dy, dx, dy, data);
                return new GridDem(nc, nr, x0 - dx / 2, y0 - dy / 2 + nr * dy, dx, dy, data);
            }
        }

        static double P(string s) => double.Parse(s, NumberStyles.Float, CultureInfo.InvariantCulture);

        /// <summary>Lector rápido de palabras separadas por espacios.</summary>
        sealed class Tokenizer
        {
            readonly TextReader _r;
            readonly char[] _buf = new char[1 << 16];
            int _len, _pos;
            readonly StringBuilder _sb = new StringBuilder(32);
            public Tokenizer(TextReader r) { _r = r; }

            int Read()
            {
                if (_pos >= _len) { _len = _r.Read(_buf, 0, _buf.Length); _pos = 0; if (_len <= 0) return -1; }
                return _buf[_pos++];
            }

            public string Next()
            {
                _sb.Clear();
                int ch;
                do { ch = Read(); } while (ch >= 0 && char.IsWhiteSpace((char)ch));
                if (ch < 0) return null;
                while (ch >= 0 && !char.IsWhiteSpace((char)ch)) { _sb.Append((char)ch); ch = Read(); }
                return _sb.ToString();
            }
        }
    }
}
