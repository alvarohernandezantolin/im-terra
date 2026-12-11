using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>Un apoyo de una línea eléctrica (spec 064c).</summary>
    public sealed class CatenarySupport
    {
        public string Name = "";
        /// <summary>PK de inserción (m).</summary>
        public double Pk;
        /// <summary>Altura libre sobre el terreno (m): la cabeza del apoyo, de donde cuelga el cable.</summary>
        public double Height = 20;
        /// <summary>Ángulo de giro (g). Solo se guarda y se lista, como en el programa de referencia.</summary>
        public double Angle;
        /// <summary>Cadena de suspensión (si no, de amarre). Solo se guarda y se lista, como en el programa de referencia.</summary>
        public bool Suspension;

        public CatenarySupport Clone() { return (CatenarySupport)MemberwiseClone(); }
    }

    /// <summary>Definición de una línea eléctrica: el fichero <c>.CTN</c> de el programa de referencia (spec 064c, RF-1).</summary>
    public sealed class CatenaryDoc
    {
        /// <summary>Primer entero del fichero (1 en todos los de el programa de referencia vistos); se conserva tal cual.</summary>
        public int Header = 1;
        /// <summary>Parámetro de la catenaria (m).</summary>
        public double K = 2000;
        /// <summary>Distancia mínima del cable al terreno (m).</summary>
        public double MinClearance = 5;
        /// <summary>Longitud de la cadena de aisladores (m). Solo se guarda y se lista, como en el programa de referencia.</summary>
        public double Insulator = 0.5;
        public readonly List<CatenarySupport> Supports = new List<CatenarySupport>();

        public byte[] ToBytes() { return CatenaryFile.ToBytes(this); }
    }

    /// <summary>Lectura y escritura del <c>.CTN</c> de el programa de referencia (spec 064c, D-18): binario little-endian sin relleno.
    /// Cabecera de 32 bytes: int32 (1), double K, double distancia mínima, double cadena, int32 número de apoyos.
    /// 48 bytes por apoyo: char[20] nombre terminado en 0, double PK, double altura libre, double ángulo, int32 tipo (0 amarre, 1 suspensión).</summary>
    public static class CatenaryFile
    {
        public const int HeaderSize = 32, SupportSize = 48, NameSize = 20;

        public static CatenaryDoc Read(string path) { return Read(File.ReadAllBytes(path)); }

        public static CatenaryDoc Read(byte[] b)
        {
            if (b == null || b.Length < HeaderSize) throw new InvalidDataException("El fichero de catenaria es demasiado corto (" + (b == null ? 0 : b.Length) + " bytes).");
            var d = new CatenaryDoc
            {
                Header = BitConverter.ToInt32(b, 0),
                K = BitConverter.ToDouble(b, 4),
                MinClearance = BitConverter.ToDouble(b, 12),
                Insulator = BitConverter.ToDouble(b, 20)
            };
            int n = BitConverter.ToInt32(b, 28);
            if (n < 0 || (long)HeaderSize + (long)SupportSize * n != b.Length)
                throw new InvalidDataException("El fichero de catenaria no cuadra: dice " + n + " apoyos y tiene " + b.Length + " bytes (deberían ser " + (HeaderSize + SupportSize * (long)Math.Max(n, 0)) + ").");
            for (int i = 0; i < n; i++)
            {
                int o = HeaderSize + SupportSize * i;
                int len = 0;
                while (len < NameSize && b[o + len] != 0) len++;
                var sb = new StringBuilder(len);
                for (int k = 0; k < len; k++) sb.Append((char)b[o + k]);
                d.Supports.Add(new CatenarySupport
                {
                    Name = sb.ToString(),
                    Pk = BitConverter.ToDouble(b, o + 20),
                    Height = BitConverter.ToDouble(b, o + 28),
                    Angle = BitConverter.ToDouble(b, o + 36),
                    Suspension = BitConverter.ToInt32(b, o + 44) != 0
                });
            }
            return d;
        }

        public static byte[] ToBytes(CatenaryDoc d)
        {
            var b = new byte[HeaderSize + SupportSize * d.Supports.Count];
            Put(b, 0, BitConverter.GetBytes(d.Header));
            Put(b, 4, BitConverter.GetBytes(d.K));
            Put(b, 12, BitConverter.GetBytes(d.MinClearance));
            Put(b, 20, BitConverter.GetBytes(d.Insulator));
            Put(b, 28, BitConverter.GetBytes(d.Supports.Count));
            for (int i = 0; i < d.Supports.Count; i++)
            {
                var s = d.Supports[i];
                int o = HeaderSize + SupportSize * i;
                string name = s.Name ?? "";
                if (name.Length > NameSize - 1) throw new ArgumentException("El nombre del apoyo «" + name + "» tiene más de " + (NameSize - 1) + " caracteres.");
                for (int k = 0; k < name.Length; k++) b[o + k] = name[k] < 256 ? (byte)name[k] : (byte)'?';
                Put(b, o + 20, BitConverter.GetBytes(s.Pk));
                Put(b, o + 28, BitConverter.GetBytes(s.Height));
                Put(b, o + 36, BitConverter.GetBytes(s.Angle));
                Put(b, o + 44, BitConverter.GetBytes(s.Suspension ? 1 : 0));
            }
            return b;
        }

        public static void Write(string path, CatenaryDoc d) { File.WriteAllBytes(path, ToBytes(d)); }

        static void Put(byte[] b, int o, byte[] v) { Buffer.BlockCopy(v, 0, b, o, v.Length); }
    }
}
