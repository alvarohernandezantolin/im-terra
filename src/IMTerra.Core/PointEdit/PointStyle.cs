using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Justificación horizontal de un texto del punto.</summary>
    public enum AttrJustify { Izquierda, Centro, Derecha }

    /// <summary>
    /// Aspecto de un texto del punto (nombre, cota o código) en <i>Cambiar Formato</i> (spec 054, RF-6): las columnas de la tabla de el programa de referencia. Altura y
    /// desplazamientos van en múltiplos de la altura del punto (la escala del bloque), así <i>Cambiar Escala</i> los conserva.
    /// </summary>
    public class AttrStyle
    {
        public bool Visible = true;
        /// <summary>Altura del texto en alturas del punto (1 = la altura del punto).</summary>
        public double Height = 1;
        /// <summary>Factor de anchura.</summary>
        public double Width = 1;
        /// <summary>Giro del texto en gradianes (0 = horizontal).</summary>
        public double Angle;
        /// <summary>Desplazamiento del punto de inserción del texto respecto del punto, en alturas del punto.</summary>
        public double DX, DY;
        public AttrJustify Justify = AttrJustify.Izquierda;
        /// <summary>Color ACI: 0 = PorBloque, 256 = PorCapa.</summary>
        public int Color;
        /// <summary>Estilo de texto; vacío = el del bloque.</summary>
        public string TextStyle = "";

        public AttrStyle Clone() { return (AttrStyle)MemberwiseClone(); }
    }

    /// <summary>
    /// Formato de punto de IM-Terra (spec 054, RF-6, D-4). Por punto: 3D, color, decimales de la cota y un <see cref="AttrStyle"/> por texto. Símbolo y
    /// tamaño son del dibujo (la definición del bloque <c>ITCP_PUNTO</c>). <see cref="Default"/> reproduce el punto de siempre.
    /// </summary>
    public class PointStyle
    {
        public bool Draw3D = true;
        /// <summary>Color ACI del punto: 256 = PorCapa.</summary>
        public int Color = 256;
        public int Decimals = 2;
        public AttrStyle Name = new AttrStyle(), Z = new AttrStyle(), Code = new AttrStyle();
        /// <summary>Símbolo (código de <see cref="PointSymbol"/>) y tamaño en alturas del punto: se aplican a todo el dibujo.</summary>
        public int Symbol = PointSymbol.DefaultCode;
        public double SymbolSize = PointSymbol.DefaultSize;

        /// <summary>Posición de cada texto en el <c>ITCP_PUNTO</c> de siempre (x 0,5; y 0,4 / −0,9 / −2,2; altura 1).</summary>
        public const double DefaultDX = 0.5, DefaultNameDY = 0.4, DefaultZDY = -0.9, DefaultCodeDY = -2.2;

        public static PointStyle Default()
        {
            return new PointStyle
            {
                Name = new AttrStyle { DX = DefaultDX, DY = DefaultNameDY },
                Z = new AttrStyle { DX = DefaultDX, DY = DefaultZDY },
                Code = new AttrStyle { DX = DefaultDX, DY = DefaultCodeDY },
            };
        }

        public PointStyle Clone()
        {
            var c = (PointStyle)MemberwiseClone();
            c.Name = Name.Clone(); c.Z = Z.Clone(); c.Code = Code.Clone();
            return c;
        }

        /// <summary>El estilo de un atributo por su etiqueta (<c>NUMERO</c>, <c>COTA</c>, <c>CODIGO</c>); <c>null</c> si es otra.</summary>
        public AttrStyle ForTag(string tag)
        {
            switch ((tag ?? "").ToUpperInvariant())
            {
                case "NUMERO": return Name;
                case "COTA": return Z;
                case "CODIGO": return Code;
                default: return null;
            }
        }

        /// <summary>Error de validación o <c>null</c>.</summary>
        public string Validate()
        {
            if (Decimals < 0 || Decimals > 8) return "Los decimales de la cota van de 0 a 8.";
            if (!PointSymbol.IsValid(Symbol)) return "Símbolo no válido.";
            if (!(SymbolSize > 0) || SymbolSize > 100) return "El tamaño del símbolo debe ser mayor que 0.";
            foreach (var a in new[] { Name, Z, Code })
            {
                if (!(a.Height > 0) || a.Height > 100) return "La altura de los textos debe ser mayor que 0.";
                if (!(a.Width > 0) || a.Width > 100) return "La anchura de los textos debe ser mayor que 0.";
                if (a.Color < 0 || a.Color > 256 || Color < 0 || Color > 256) return "Los colores van de 0 (PorBloque) a 256 (PorCapa).";
                if (double.IsNaN(a.DX) || double.IsNaN(a.DY) || double.IsNaN(a.Angle)) return "Las posiciones y los ángulos deben ser números.";
            }
            return null;
        }
    }

    /// <summary>Geometría de un símbolo en coordenadas del bloque (escala 1 = altura del punto).</summary>
    public class SymbolGeometry
    {
        /// <summary>Segmentos como {x1, y1, x2, y2}.</summary>
        public List<double[]> Segments = new List<double[]>();
        /// <summary>Radios de los círculos centrados en el punto.</summary>
        public List<double> Circles = new List<double>();
    }

    /// <summary>
    /// Los 20 símbolos de el programa de referencia (spec 054, RF-6): los de <c>PDMODE</c> 0 (punto), 1 (nada), 2 (+), 3 (×) y 4 (raya hacia arriba) solos o con
    /// círculo (+32), cuadrado (+64) o ambos (+96) [APP §70]. Se dibujan con líneas y círculos dentro del bloque (el <c>POINT</c> del centro se deja
    /// siempre para poder designar el punto); no dependen del <c>PDMODE</c> del dibujo.
    /// </summary>
    public static class PointSymbol
    {
        /// <summary>El de siempre de IM-Terra: un aspa de 0,6 (±0,3).</summary>
        public const int DefaultCode = 3;
        public const double DefaultSize = 0.6;

        public static readonly int[] Codes = { 0, 1, 2, 3, 4, 32, 33, 34, 35, 36, 64, 65, 66, 67, 68, 96, 97, 98, 99, 100 };

        public static bool IsValid(int code) { return Codes.Contains(code); }

        /// <summary>Nombre corto para las listas.</summary>
        public static string Describe(int code)
        {
            string[] b = { "punto", "nada", "+", "×", "|" };
            if (!IsValid(code)) return "?";
            string s = b[code % 32];
            if ((code & 96) == 96) return s + " con círculo y cuadrado";
            if ((code & 64) != 0) return s + " con cuadrado";
            if ((code & 32) != 0) return s + " con círculo";
            return s;
        }

        public static SymbolGeometry Geometry(int code, double size)
        {
            if (!IsValid(code)) code = DefaultCode;
            if (!(size > 0)) size = DefaultSize;
            double h = size / 2;
            var g = new SymbolGeometry();
            switch (code % 32)
            {
                case 2:
                    g.Segments.Add(new[] { -h, 0, h, 0 });
                    g.Segments.Add(new[] { 0, -h, 0, h });
                    break;
                case 3:
                    g.Segments.Add(new[] { -h, -h, h, h });
                    g.Segments.Add(new[] { -h, h, h, -h });
                    break;
                case 4:
                    g.Segments.Add(new[] { 0, 0, 0, h });
                    break;
            }
            if ((code & 32) != 0) g.Circles.Add(h);
            if ((code & 64) != 0)
            {
                g.Segments.Add(new[] { -h, -h, h, -h });
                g.Segments.Add(new[] { h, -h, h, h });
                g.Segments.Add(new[] { h, h, -h, h });
                g.Segments.Add(new[] { -h, h, -h, -h });
            }
            return g;
        }
    }
}
