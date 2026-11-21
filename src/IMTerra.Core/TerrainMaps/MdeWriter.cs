using System;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Escribe una malla en el formato binario <c>.MDE</c> de el programa de referencia (cabecera «MLB» de 48 bytes, origen en el centro del nodo
    /// inferior izquierdo, cotas <c>float32</c> de sur a norte, sin dato = −9,876543·10⁹). Es el inverso de <see cref="GridDem.ReadMde"/>
    /// (spec 023, RF-7: el «…_roughness.MDE» del mapa de rugosidad).
    /// </summary>
    public static class MdeWriter
    {
        public const float NoData = -9.876543e9f;

        public static byte[] ToBytes(GridDem g)
        {
            if (g == null) throw new ArgumentNullException(nameof(g));
            int nc = g.Cols, nr = g.Rows;
            using (var ms = new MemoryStream(48 + nc * nr * 4))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(48);
                bw.Write(Encoding.ASCII.GetBytes("MLB"));
                bw.Write((byte)0);
                bw.Write(g.X0 + g.Dx / 2);
                bw.Write(g.Y0 - nr * g.Dy + g.Dy / 2);
                bw.Write(g.Dx);
                bw.Write(g.Dy);
                bw.Write(nc);
                bw.Write(nr);
                for (int r = nr - 1; r >= 0; r--)
                    for (int c = 0; c < nc; c++)
                    {
                        float v = g.Data[r * nc + c];
                        bw.Write(float.IsNaN(v) ? NoData : v);
                    }
                bw.Flush();
                return ms.ToArray();
            }
        }

        /// <summary>Escribe la malla en un fichero temporal de la misma carpeta y lo coloca en su sitio (sin dejar ficheros a medias).</summary>
        public static void Write(string path, GridDem g)
        {
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, ToBytes(g));
            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
        }
    }
}
