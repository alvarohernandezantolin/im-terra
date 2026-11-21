using System;
using System.IO;
using BitMiracle.LibTiff.Classic;

namespace IMTerra.Core
{
    /// <summary>
    /// Imágenes de los mapas (spec 023, RF-11): TIFF sin compresión de 24 bits (RGB) o de 8 bits (escala de grises, para el sombreado), escrito por tiras
    /// con <c>BitMiracle.LibTiff.NET</c> (ya está en el núcleo) y acompañado de su fichero de mundo <c>.tfw</c>, como los que genera el programa de referencia.
    /// La transparencia (%) no va en el fichero: la aplica el CAD al insertar la imagen.
    /// </summary>
    public static class MapImage
    {
        /// <summary>Colores por píxel (<c>R + 256·G + 65536·B</c>, fila superior primero) → bytes RGB; un color negativo (sin color o sin dato) sale negro, como en el programa de referencia.</summary>
        public static byte[] RgbFromColors(int[] colors)
        {
            var rgb = new byte[colors.Length * 3];
            for (int i = 0; i < colors.Length; i++)
            {
                int c = colors[i];
                if (c < 0) continue;
                rgb[3 * i] = (byte)(c & 255); rgb[3 * i + 1] = (byte)((c >> 8) & 255); rgb[3 * i + 2] = (byte)((c >> 16) & 255);
            }
            return rgb;
        }

        /// <summary>Fichero de mundo de una imagen con un píxel por <b>nodo</b> de la malla (rugosidad, sombras, visibilidad): referido al centro del primer píxel.</summary>
        public static WorldFile NodeWorldFile(GridDem g)
        {
            return new WorldFile { A = g.Dx, B = 0, C = g.CellX(0), D = 0, E = -g.Dy, F = g.CellY(0) };
        }

        /// <summary>Fichero de mundo de una imagen con un píxel por <b>celda de cuatro nodos</b> (alturas): el primer píxel está centrado entre los cuatro primeros nodos.</summary>
        public static WorldFile CellWorldFile(GridDem g)
        {
            return new WorldFile { A = g.Dx, B = 0, C = g.CellX(0) + g.Dx / 2, D = 0, E = -g.Dy, F = g.CellY(0) - g.Dy / 2 };
        }

        /// <summary>Escribe un TIFF RGB (<paramref name="rgb"/> = 3 bytes por píxel, fila superior primero) y, si se da, su <c>.tfw</c>.</summary>
        public static void WriteRgb(string path, int width, int height, byte[] rgb, WorldFile world)
        {
            if (rgb == null || rgb.Length != width * height * 3) throw new ArgumentException("El número de bytes no corresponde a " + width + " × " + height + " píxeles RGB.");
            Write(path, width, height, 3, rgb, world);
        }

        /// <summary>Escribe un TIFF de 8 bits (0 = sin dato) y, si se da, su <c>.tfw</c>.</summary>
        public static void WriteGray(string path, int width, int height, byte[] gray, WorldFile world)
        {
            if (gray == null || gray.Length != width * height) throw new ArgumentException("El número de bytes no corresponde a " + width + " × " + height + " píxeles.");
            Write(path, width, height, 1, gray, world);
        }

        static void Write(string path, int width, int height, int samples, byte[] data, WorldFile world)
        {
            if (width < 1 || height < 1) throw new ArgumentException("La imagen no tiene píxeles.");
            string tmp = path + ".tmp";
            try
            {
                using (var tif = Tiff.Open(tmp, "w"))
                {
                    if (tif == null) throw new IOException("No se pudo crear " + path);
                    tif.SetField(TiffTag.IMAGEWIDTH, width);
                    tif.SetField(TiffTag.IMAGELENGTH, height);
                    tif.SetField(TiffTag.BITSPERSAMPLE, 8);
                    tif.SetField(TiffTag.SAMPLESPERPIXEL, samples);
                    tif.SetField(TiffTag.PHOTOMETRIC, samples == 3 ? Photometric.RGB : Photometric.MINISBLACK);
                    tif.SetField(TiffTag.PLANARCONFIG, PlanarConfig.CONTIG);
                    tif.SetField(TiffTag.COMPRESSION, Compression.NONE);
                    tif.SetField(TiffTag.ORIENTATION, Orientation.TOPLEFT);
                    tif.SetField(TiffTag.ROWSPERSTRIP, Math.Max(1, Math.Min(height, 8192 / Math.Max(1, width * samples) + 1)));
                    int stride = width * samples;
                    var row = new byte[stride];
                    for (int y = 0; y < height; y++)
                    {
                        Buffer.BlockCopy(data, y * stride, row, 0, stride);
                        if (!tif.WriteScanline(row, y)) throw new IOException("Error al escribir la fila " + y + " de " + path);
                    }
                }
                if (File.Exists(path)) File.Delete(path);
                File.Move(tmp, path);
            }
            finally { if (File.Exists(tmp)) File.Delete(tmp); }
            if (world != null) world.Write(WorldFile.DefaultPath(path));
        }
    }
}
