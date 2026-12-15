using System;
using System.Linq;
using IMTerra.Core;

namespace CoreTests
{
    /// <summary>Operaciones del cuadro «Definición de Guitarras» (spec 035, RF-7).</summary>
    static partial class Program
    {
        static void TestGuitarEdit()
        {
            var g = new GuitarDefinition();
            Check(GuitarEdit.Add(g, GuitarElementType.Terrain) == 0 && GuitarEdit.Add(g, GuitarElementType.OriginDistance) == 1 && GuitarEdit.Add(g, GuitarElementType.Slopes, false, 0) == 1, "añadir al final y tras una posición");
            Check(g.Elements.Select(e => e.Type).SequenceEqual(new[] { GuitarElementType.Terrain, GuitarElementType.Slopes, GuitarElementType.OriginDistance }), "orden tras añadir");
            Check(GuitarEdit.Move(g, 2, -1) == 1 && g.Elements[1].Type == GuitarElementType.OriginDistance, "subir");
            Check(GuitarEdit.Move(g, 0, -1) == 0 && GuitarEdit.Move(g, 2, 1) == 2, "no se sale de los extremos");
            Check(GuitarEdit.Remove(g, 2) == 1 && g.Elements.Count == 2, "quitar el último deja seleccionado el anterior");
            Check(GuitarEdit.Remove(g, 0) == 0 && GuitarEdit.Remove(g, 0) == -1 && g.Elements.Count == 0, "quitar todos");
            Check(ThrowsRange(() => GuitarEdit.Remove(g, 0)) && ThrowsRange(() => GuitarEdit.Move(g, 3, 1)), "posiciones fuera de rango");
            GuitarEdit.Add(g, GuitarElementType.Terrain); GuitarEdit.Add(g, GuitarElementType.Terrain, true);
            var av = GuitarEdit.Available(g).Select(c => c.Type).ToList();
            Check(!av.Contains(GuitarElementType.Terrain) && av.Contains(GuitarElementType.Grade) && av.Contains(GuitarElementType.User), "el terreno solo cabe dos veces; los demás una");
            GuitarEdit.Add(g, GuitarElementType.Codes);
            Check(!GuitarEdit.Available(g).Any(c => c.Type == GuitarElementType.Codes), "un elemento no repetible desaparece de la lista de disponibles");
            Check(GuitarEdit.Describe(g.Elements[1]) == "Cotas de Terreno (2.º)", "descripción del segundo terreno: " + GuitarEdit.Describe(g.Elements[1]));
            g.Elements[0].Enabled = false;
            Check(GuitarEdit.Describe(g.Elements[0]).EndsWith("[desactivado]"), "descripción de un elemento desactivado");
            Check(GuitarEdit.Check(new GuitarDefinition()).Count == 1, "guitarra vacía: aviso");
            var w = GuitarEdit.Check(GuitarDefinition.Template(RefProgram.CodeLower));
            Check(w.Count == 1 && w[0].Contains("rasante"), "plantilla de referencia: aviso de que la rasante añade sus filas: " + string.Join(" | ", w));
            GuitarEdit.Clear(g);
            Check(g.Elements.Count == 0, "borrar todo");
        }
    }
}
