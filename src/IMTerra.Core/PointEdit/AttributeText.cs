using System;

namespace IMTerra.Core
{
    /// <summary>Capas de «Convertir atributos a texto» (spec 053, RF-4): por defecto las de el programa de referencia (§69).</summary>
    public class AttributeTextOptions
    {
        public string PointLayer = "PUNTOS_1";
        public string NameLayer = "PUNTOS-N_1";
        public string ZLayer = "PUNTOS-Z_1";
        public string CodeLayer = "PUNTOS-CODIGOS_1";
        /// <summary>Borra los puntos (bloques) tras crear los textos.</summary>
        public bool ErasePoints;
    }

    /// <summary>
    /// Reglas de «Convertir atributos a texto» (D-4): un punto simple por punto y un texto por atributo visible y no vacío, con su aspecto real,
    /// en la capa de su tipo; las capas que se crean llevan los colores de el programa de referencia (2 puntos, 7 nombre, 1 cota, 3 código).
    /// </summary>
    public static class AttributeText
    {
        /// <summary>Capa del texto de un atributo por su etiqueta: NUMERO → nombre, COTA → cota, CODIGO → código; otras, la del nombre.</summary>
        public static string LayerFor(AttributeTextOptions o, string tag)
        {
            string t = (tag ?? "").Trim().ToUpperInvariant();
            if (t == "COTA" || t == "Z") return o.ZLayer;
            if (t == "CODIGO" || t == "CÓDIGO") return o.CodeLayer;
            return o.NameLayer;
        }

        /// <summary>¿Da texto el atributo? Solo los visibles con algo escrito.</summary>
        public static bool MakesText(string text, bool invisible) { return !invisible && !string.IsNullOrWhiteSpace(text); }

        /// <summary>Color con que se crea una de las cuatro capas (el de el programa de referencia); 7 si no es ninguna.</summary>
        public static short LayerColor(AttributeTextOptions o, string layer)
        {
            if (Same(layer, o.PointLayer)) return 2;
            if (Same(layer, o.ZLayer)) return 1;
            if (Same(layer, o.CodeLayer)) return 3;
            return 7;
        }

        static bool Same(string a, string b) { return string.Equals((a ?? "").Trim(), (b ?? "").Trim(), StringComparison.OrdinalIgnoreCase); }
    }
}
