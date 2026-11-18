using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BitMiracle.LibTiff.Classic;

namespace IMTerra.Core
{
    /// <summary>
    /// Lectura de GeoTIFF: las etiquetas geográficas se leen directamente del fichero
    /// (TIFF clásico y BigTIFF) y los píxeles se decodifican con LibTiff.NET.
    /// </summary>
    public static class GeoTiff
    {
        const int TagPixelScale = 33550;
        const int TagTiepoint = 33922;
        const int TagTransform = 34264;
        const int TagGeoKeys = 34735;
        const int TagGdalNoData = 42113;

        /// <summary>Georreferencia como fichero de mundo: X = A*col + B*row + C ; Y = D*col + E*row + F (centro de píxel).</summary>
        public static WorldFile ReadGeoreference(string path, out int width, out int height)
        {
            var tags = ReadFirstIfd(path);
            width = (int)Num(tags, 256, 0);
            height = (int)Num(tags, 257, 0);
            bool pixelIsPoint = false;
            if (tags.TryGetValue(TagGeoKeys, out var gk) && gk is double[] keys)
            {
                for (int i = 4; i + 3 < keys.Length; i += 4)
                    if ((int)keys[i] == 1025 && (int)keys[i + 1] == 0 && (int)keys[i + 3] == 2) pixelIsPoint = true;
            }

            double a, b, c, d, e, f;
            if (tags.TryGetValue(TagTransform, out var mt) && mt is double[] m && m.Length >= 8)
            {
                a = m[0]; b = m[1]; c = m[3];
                d = m[4]; e = m[5]; f = m[7];
            }
            else if (tags.TryGetValue(TagPixelScale, out var ps) && ps is double[] s &&
                     tags.TryGetValue(TagTiepoint, out var tp) && tp is double[] t && t.Length >= 6)
            {
                a = s[0]; b = 0; d = 0; e = -s[1];
                c = t[3] - t[0] * a;
                f = t[4] - t[1] * e;
            }
            else return null;

            // Pasar de esquina (PixelIsArea) a centro de píxel, que es lo que usa el fichero de mundo
            if (!pixelIsPoint)
            {
                c += 0.5 * a + 0.5 * b;
                f += 0.5 * d + 0.5 * e;
            }
            return new WorldFile { A = a, B = b, C = c, D = d, E = e, F = f };
        }

        public static GridDem ReadDem(string path)
        {
            var wf = ReadGeoreference(path, out int w, out int h);
            if (wf == null) throw new InvalidDataException("El TIFF no contiene georreferencia (GeoTIFF).");
            if (Math.Abs(wf.B) > 1e-12 || Math.Abs(wf.D) > 1e-12)
                throw new NotSupportedException("Mallas GeoTIFF giradas no soportadas.");
            var tags = ReadFirstIfd(path);
            double nodata = double.NaN;
            if (tags.TryGetValue(TagGdalNoData, out var nd) && nd is string nds)
                double.TryParse(nds.Trim('\0', ' '), NumberStyles.Float, CultureInfo.InvariantCulture, out nodata);

            var data = new float[w * h];
            Tiff.SetErrorHandler(SilentHandler.Instance); // las etiquetas GeoTIFF las lee ReadFirstIfd
            using (Tiff tif = Tiff.Open(path, "r"))
            {
                if (tif == null) throw new InvalidDataException("No se puede abrir el TIFF.");
                int bps = Field(tif, TiffTag.BITSPERSAMPLE, 8);
                int spp = Field(tif, TiffTag.SAMPLESPERPIXEL, 1);
                var fmt = (SampleFormat)Field(tif, TiffTag.SAMPLEFORMAT, (int)SampleFormat.UINT);
                int planar = Field(tif, TiffTag.PLANARCONFIG, (int)PlanarConfig.CONTIG);
                int bytes = bps / 8;
                if (bytes == 0) throw new NotSupportedException("Profundidad de bits no soportada: " + bps);
                int pixStride = planar == (int)PlanarConfig.CONTIG ? spp * bytes : bytes;

                if (tif.IsTiled())
                {
                    int tw = Field(tif, TiffTag.TILEWIDTH, 0), th = Field(tif, TiffTag.TILELENGTH, 0);
                    var buf = new byte[tif.TileSize()];
                    for (int ty = 0; ty < h; ty += th)
                        for (int tx = 0; tx < w; tx += tw)
                        {
                            tif.ReadTile(buf, 0, tx, ty, 0, 0);
                            for (int r = 0; r < th && ty + r < h; r++)
                                for (int c = 0; c < tw && tx + c < w; c++)
                                    data[(ty + r) * w + tx + c] = Decode(buf, (r * tw + c) * pixStride, bps, fmt);
                        }
                }
                else
                {
                    var line = new byte[tif.ScanlineSize()];
                    for (int r = 0; r < h; r++)
                    {
                        tif.ReadScanline(line, r, 0);
                        for (int c = 0; c < w; c++)
                            data[r * w + c] = Decode(line, c * pixStride, bps, fmt);
                    }
                }
            }
            for (int i = 0; i < data.Length; i++)
            {
                float v = data[i];
                if (!double.IsNaN(nodata) && Math.Abs(v - nodata) < 1e-3) data[i] = float.NaN;
                else if (v < -1e30f || v > 1e30f || v == -32767f || v == -3.4028235e38f) data[i] = float.NaN;
            }
            // Esquina superior izquierda a partir del centro del píxel (0,0)
            double dx = wf.A, dy = -wf.E;
            return new GridDem(w, h, wf.C - dx / 2, wf.F + dy / 2, dx, dy, data);
        }

        /// <summary>Evita que LibTiff escriba avisos (etiquetas GeoTIFF desconocidas) en la consola.</summary>
        sealed class SilentHandler : TiffErrorHandler
        {
            public static readonly SilentHandler Instance = new SilentHandler();
            public override void WarningHandler(Tiff tif, string method, string format, params object[] args) { }
            public override void WarningHandlerExt(Tiff tif, object clientData, string method, string format, params object[] args) { }
        }

        static int Field(Tiff tif, TiffTag tag, int def)
        {
            var v = tif.GetField(tag);
            return v != null && v.Length > 0 ? v[0].ToInt() : def;
        }

        static float Decode(byte[] b, int o, int bps, SampleFormat fmt)
        {
            switch (bps)
            {
                case 8: return fmt == SampleFormat.INT ? (float)(sbyte)b[o] : b[o];
                case 16: return fmt == SampleFormat.INT ? BitConverter.ToInt16(b, o) : (float)BitConverter.ToUInt16(b, o);
                case 32:
                    if (fmt == SampleFormat.IEEEFP) return BitConverter.ToSingle(b, o);
                    return fmt == SampleFormat.INT ? BitConverter.ToInt32(b, o) : (float)BitConverter.ToUInt32(b, o);
                case 64:
                    return fmt == SampleFormat.IEEEFP ? (float)BitConverter.ToDouble(b, o) : BitConverter.ToInt64(b, o);
            }
            throw new NotSupportedException("Profundidad de bits no soportada: " + bps);
        }

        static double Num(Dictionary<int, object> tags, int tag, double def)
            => tags.TryGetValue(tag, out var v) && v is double[] a && a.Length > 0 ? a[0] : def;

        /// <summary>Lee las etiquetas del primer IFD. Valores numéricos como double[], ASCII como string.</summary>
        public static Dictionary<int, object> ReadFirstIfd(string path)
        {
            var res = new Dictionary<int, object>();
            using (var fs = File.OpenRead(path))
            using (var br = new BinaryReader(fs))
            {
                var bo = br.ReadBytes(2);
                bool le = bo[0] == (byte)'I';
                if (!le && bo[0] != (byte)'M') throw new InvalidDataException("No es un fichero TIFF.");
                int magic = U16(br, le);
                bool big = magic == 43;
                if (magic != 42 && !big) throw new InvalidDataException("No es un fichero TIFF.");
                long ifd;
                if (big) { U16(br, le); U16(br, le); ifd = (long)U64(br, le); }
                else ifd = U32(br, le);

                fs.Position = ifd;
                long count = big ? (long)U64(br, le) : U16(br, le);
                long entrySize = big ? 20 : 12;
                long first = fs.Position;
                for (long i = 0; i < count; i++)
                {
                    fs.Position = first + i * entrySize;
                    int tag = U16(br, le);
                    int type = U16(br, le);
                    long n = big ? (long)U64(br, le) : U32(br, le);
                    int size = TypeSize(type);
                    if (size == 0 || n <= 0 || n > 10_000_000) continue;
                    long total = n * size;
                    long inline = big ? 8 : 4;
                    long dataPos = total <= inline ? fs.Position : (big ? (long)U64(br, le) : U32(br, le));
                    // Sólo interesan etiquetas pequeñas o las geográficas
                    if (tag > 400 && tag < 33000) continue;
                    fs.Position = dataPos;
                    if (type == 2)
                    {
                        res[tag] = Encoding.ASCII.GetString(br.ReadBytes((int)n)).TrimEnd('\0');
                        continue;
                    }
                    if (n > 100000) continue;
                    var vals = new double[n];
                    for (long k = 0; k < n; k++) vals[k] = ReadValue(br, type, le);
                    res[tag] = vals;
                }
            }
            return res;
        }

        static int TypeSize(int type)
        {
            switch (type)
            {
                case 1: case 2: case 6: case 7: return 1;
                case 3: case 8: return 2;
                case 4: case 9: case 11: case 13: return 4;
                case 5: case 10: case 12: case 16: case 17: case 18: return 8;
                default: return 0;
            }
        }

        static double ReadValue(BinaryReader br, int type, bool le)
        {
            switch (type)
            {
                case 1: case 7: return br.ReadByte();
                case 6: return (sbyte)br.ReadByte();
                case 3: return U16(br, le);
                case 8: return (short)U16(br, le);
                case 4: case 13: return U32(br, le);
                case 9: return (int)U32(br, le);
                case 5: { double num = U32(br, le), den = U32(br, le); return den == 0 ? 0 : num / den; }
                case 10: { double num = (int)U32(br, le), den = (int)U32(br, le); return den == 0 ? 0 : num / den; }
                case 11: return BitConverter.ToSingle(Bytes(br, 4, le), 0);
                case 12: return BitConverter.ToDouble(Bytes(br, 8, le), 0);
                case 16: case 18: return U64(br, le);
                case 17: return (long)U64(br, le);
            }
            return 0;
        }

        static byte[] Bytes(BinaryReader br, int n, bool le)
        {
            var b = br.ReadBytes(n);
            if (le != BitConverter.IsLittleEndian) Array.Reverse(b);
            return b;
        }

        static int U16(BinaryReader br, bool le) => BitConverter.ToUInt16(Bytes(br, 2, le), 0);
        static uint U32(BinaryReader br, bool le) => BitConverter.ToUInt32(Bytes(br, 4, le), 0);
        static ulong U64(BinaryReader br, bool le) => BitConverter.ToUInt64(Bytes(br, 8, le), 0);
    }
}
