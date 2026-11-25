using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Operaciones del cuadro «Definición de Guitarras» (spec 035, RF-7): añadir, quitar, mover, borrar todo y describir elementos. La ventana solo las llama.</summary>
    public static class GuitarEdit
    {
        /// <summary>Añade un elemento al final (o tras la posición <paramref name="after"/>); devuelve su posición.</summary>
        public static int Add(GuitarDefinition g, GuitarElementType type, bool second = false, int after = -1)
        {
            var c = GuitarDefinition.Entry(type);
            if (c == null) throw new ArgumentException("El tipo de elemento no está en el catálogo.");
            var e = GuitarDefinition.NewElement(type, second);
            int pos = after < 0 || after >= g.Elements.Count ? g.Elements.Count : after + 1;
            g.Elements.Insert(pos, e);
            return pos;
        }

        /// <summary>Quita el elemento de la posición dada; devuelve la posición que debe quedar seleccionada (-1 si no queda ninguno).</summary>
        public static int Remove(GuitarDefinition g, int index)
        {
            if (index < 0 || index >= g.Elements.Count) throw new ArgumentOutOfRangeException("index", "No hay ningún elemento en esa posición.");
            g.Elements.RemoveAt(index);
            return g.Elements.Count == 0 ? -1 : Math.Min(index, g.Elements.Count - 1);
        }

        /// <summary>Sube (<paramref name="delta"/> = -1) o baja (+1) un elemento; devuelve su nueva posición (la misma si no puede moverse).</summary>
        public static int Move(GuitarDefinition g, int index, int delta)
        {
            if (index < 0 || index >= g.Elements.Count) throw new ArgumentOutOfRangeException("index", "No hay ningún elemento en esa posición.");
            int to = index + delta;
            if (to < 0 || to >= g.Elements.Count) return index;
            var e = g.Elements[index];
            g.Elements.RemoveAt(index);
            g.Elements.Insert(to, e);
            return to;
        }

        public static void Clear(GuitarDefinition g) { g.Elements.Clear(); }

        /// <summary>Elementos del catálogo que se pueden añadir: el terreno y la rasante hasta dos veces (1.º y 2.º), los de usuario y parámetros hasta ocho y los demás una vez.</summary>
        public static List<GuitarCatalogEntry> Available(GuitarDefinition g)
        {
            return GuitarDefinition.Catalog.Where(c =>
            {
                int n = g.Elements.Count(e => e.Type == c.Type);
                if (c.Type == GuitarElementType.User || c.Type == GuitarElementType.Parametric) return n < 8;
                if (c.Type == GuitarElementType.Terrain || c.Type == GuitarElementType.Grade) return n < 2;
                return n == 0;
            }).ToList();
        }

        /// <summary>Línea de la lista de composición: «Cotas de Terreno (2.º)».</summary>
        public static string Describe(GuitarElement e)
        {
            string s = string.IsNullOrEmpty(e.Title) ? GuitarDefinition.NameOf(e.Type) : e.Title;
            if (e.Second) s += " (2.º)";
            if (!e.Enabled) s += " [desactivado]";
            if (e.Type == GuitarElementType.Unsupported) s += " [no soportado]";
            return s;
        }

        /// <summary>Avisos de la composición: elementos de rasante o de eje que el perfil no puede dibujar por sí mismo, guitarra vacía, elementos sin soporte.</summary>
        public static List<string> Check(GuitarDefinition g)
        {
            var w = new List<string>();
            if (g.Active.Count() == 0) w.Add("La guitarra no tiene ningún elemento activo.");
            if (g.Elements.Any(e => e.Type == GuitarElementType.Unsupported)) w.Add("Hay elementos de el programa de referencia sin soporte (catenaria, redes…): se conservan desactivados.");
            if (GuitarGrade.GradeElements(g).Any()) w.Add("Los elementos de rasante (" + string.Join(", ", GuitarGrade.GradeElements(g).Select(e => e.Title)) + ") los añade el comando de la rasante.");
            var axis = g.Active.Where(e => { var c = GuitarDefinition.Entry(e.Type); return c != null && c.NeedsAxis; }).ToList();
            if (axis.Count > 0) w.Add("Los elementos de eje (" + string.Join(", ", axis.Select(e => e.Title)) + ") aún no se dibujan con el perfil.");
            return w;
        }
    }
}
