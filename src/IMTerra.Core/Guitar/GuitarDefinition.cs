using System;
using System.Collections.Generic;
using System.Linq;

namespace IMTerra.Core
{
    /// <summary>Tipos de elemento de una guitarra (spec 035). El orden del enum no es el de dibujo; el de dibujo lo da la lista de la guitarra.</summary>
    public enum GuitarElementType
    {
        Slopes = 1, CutRed = 2, FillRed = 3, Grade = 4, Terrain = 5, OriginDistance = 6, PartialDistance = 7,
        ProfileNumber = 8, Codes = 9, Kilometrage = 10, Distance3D = 11, GradeAngles = 12, TurnAngles = 13,
        Curvature = 14, Cant = 15, Widening = 16, TerrainSlopes = 17, GradeTerrain = 18, SlopeDifference = 19,
        User = 20, Parametric = 21,
        /// <summary>Elemento de el programa de referencia que IM-Terra no implementa (catenaria, redes, bloques…): se conserva desactivado.</summary>
        Unsupported = 99
    }

    /// <summary>Una fila de la guitarra.</summary>
    public sealed class GuitarElement
    {
        public GuitarElementType Type;
        /// <summary>Título de la fila a la izquierda.</summary>
        public string Title = "";
        /// <summary>2.º terreno o 2.ª rasante (según el tipo).</summary>
        public bool Second;
        /// <summary>Alto de la fila en unidades de dibujo: 16 (6 en las pendientes) en el programa de referencia, el doble del valor del fichero [APP §46].</summary>
        public double RowHeight = 16;
        public int Decimals = 3;
        public bool Enabled = true;
        public int Color = 7;
        /// <summary>Texto del elemento «Usuario» o plantilla del «Definido por parámetros» (<c>%P</c> P.K., <c>%D</c> distancia, <c>%Z</c> cota).</summary>
        public string Text = "";
        /// <summary>Nombre original en el fichero de el programa de referencia (para los elementos no soportados).</summary>
        public string SourceName = "";

        public GuitarElement Clone() { return (GuitarElement)MemberwiseClone(); }
    }

    /// <summary>Datos de un tipo del catálogo.</summary>
    public sealed class GuitarCatalogEntry
    {
        public GuitarElementType Type;
        public string Name;
        /// <summary>Número de tipo en el <c>.GTR</c> de el programa de referencia (0 = no observado).</summary>
        public int GtrCode;
        public bool Longitudinal, Cross;
        /// <summary>Necesita eje (<c>.EJE</c>/<c>.PER</c>) para calcularse.</summary>
        public bool NeedsAxis;
        /// <summary>Necesita una rasante.</summary>
        public bool NeedsGrade;
    }

    /// <summary>Guitarra: lista ordenada de elementos (de arriba abajo, como en el cuadro de el programa de referencia) más opciones y escalas (spec 035).</summary>
    public sealed class GuitarDefinition
    {
        public string Name = "Guitarra";
        public List<GuitarElement> Elements = new List<GuitarElement>();
        public double HScale = 1000, VScale = 1000, CurvatureScale = 100;
        /// <summary>
        /// «longitudinal» o «transversal» en las guitarras propias de IM-Terra: no las dibuja el motor nuevo sino el código anterior de <c>ITPERLON</c> o <c>ITTRADIBUJAR</c>,
        /// de modo que quien no elija guitarra obtiene exactamente el dibujo de siempre (RF-6). Vacío en las demás.
        /// </summary>
        public string Legacy = "";
        public bool SingularPoints = true, VerticalCurves = true, SpecifiedDistances, GradeExtremes, Sawtooth, Frame;

        public GuitarDefinition Clone()
        {
            var g = (GuitarDefinition)MemberwiseClone();
            g.Elements = Elements.Select(e => e.Clone()).ToList();
            return g;
        }

        /// <summary>Elementos activos, de arriba abajo.</summary>
        public IEnumerable<GuitarElement> Active { get { return Elements.Where(e => e.Enabled && e.Type != GuitarElementType.Unsupported); } }

        // ---- Catálogo ----

        static GuitarCatalogEntry E(GuitarElementType t, string name, int gtr, bool lon, bool cross, bool axis = false, bool grade = false)
        {
            return new GuitarCatalogEntry { Type = t, Name = name, GtrCode = gtr, Longitudinal = lon, Cross = cross, NeedsAxis = axis, NeedsGrade = grade };
        }

        /// <summary>Catálogo de los elementos del alcance de la spec 035 [APP §41.3; formato_GTR.md §4].</summary>
        public static readonly IList<GuitarCatalogEntry> Catalog = new List<GuitarCatalogEntry>
        {
            E(GuitarElementType.Slopes, "Pendientes", 1, true, false, false, true),
            E(GuitarElementType.CutRed, "Cotas Rojas Desmonte", 2, true, true, false, true),
            E(GuitarElementType.FillRed, "Cotas Rojas Terraplén", 3, true, true, false, true),
            E(GuitarElementType.Grade, "Cotas de Rasante", 4, true, true, false, true),
            E(GuitarElementType.Terrain, "Cotas de Terreno", 5, true, true),
            E(GuitarElementType.OriginDistance, "Distancias a Origen", 6, true, true),
            E(GuitarElementType.PartialDistance, "Distancias Parciales", 7, true, false),
            E(GuitarElementType.ProfileNumber, "Numeración de Perfiles", 0, false, true),
            E(GuitarElementType.Codes, "Códigos", 0, false, true),
            E(GuitarElementType.Kilometrage, "Kilometraje", 0, true, false),
            E(GuitarElementType.Distance3D, "Distancia Origen 3D", 0, true, false),
            E(GuitarElementType.GradeAngles, "Ángulos de Rasante", 0, true, false, false, true),
            E(GuitarElementType.TurnAngles, "Ángulos de Giro", 0, true, false, true),
            E(GuitarElementType.Curvature, "Diagrama de Curvatura", 0, true, false, true),
            E(GuitarElementType.Cant, "Diagrama de Peraltes", 0, true, false, true),
            E(GuitarElementType.Widening, "Sobreanchos", 0, true, false, true),
            E(GuitarElementType.TerrainSlopes, "Pendientes Terreno", 0, true, false),
            E(GuitarElementType.GradeTerrain, "Cotas Rasante/Terreno", 0, true, false, false, true),
            E(GuitarElementType.SlopeDifference, "Dif. Pendientes Rasantes", 0, true, false, false, true),
            E(GuitarElementType.User, "Usuario", 0, true, true),
            E(GuitarElementType.Parametric, "Definido por Parámetros", 0, true, true),
        };

        public static GuitarCatalogEntry Entry(GuitarElementType t) { return Catalog.FirstOrDefault(c => c.Type == t); }

        public static string NameOf(GuitarElementType t) { var c = Entry(t); return c != null ? c.Name : "Elemento no soportado"; }

        public static GuitarElementType TypeOfGtrCode(int code)
        {
            var c = Catalog.FirstOrDefault(x => x.GtrCode == code && x.GtrCode != 0);
            return c != null ? c.Type : GuitarElementType.Unsupported;
        }

        /// <summary>Elemento nuevo con el título y la altura de fila por defecto de su tipo [APP §46].</summary>
        public static GuitarElement NewElement(GuitarElementType t, bool second = false)
        {
            string title = NameOf(t);
            if (t == GuitarElementType.FillRed) title = "Cotas Rojas Terraplen";   // sin tilde, como lo rotula el programa de referencia [APP §46]
            return new GuitarElement { Type = t, Title = title, Second = second, RowHeight = t == GuitarElementType.Slopes ? 6 : 16, Decimals = t == GuitarElementType.Slopes ? 4 : 3 };
        }

        // ---- Plantillas ----

        static GuitarDefinition Make(string name, double hs, double vs, double cs, params GuitarElement[] els)
        {
            var g = new GuitarDefinition { Name = name, HScale = hs, VScale = vs, CurvatureScale = cs };
            g.Elements.AddRange(els);
            return g;
        }

        static GuitarElement El(GuitarElementType t, bool second = false) { return NewElement(t, second); }

        /// <summary>Plantillas con las guitarras de el programa de referencia (sin los elementos exclusivos de catenaria y redes) [formato_GTR.md §2].</summary>
        public static IList<GuitarDefinition> Templates()
        {
            var T = GuitarElementType.Terrain; var O = GuitarElementType.OriginDistance; var P = GuitarElementType.PartialDistance;
            var G = GuitarElementType.Grade; var S = GuitarElementType.Slopes; var C = GuitarElementType.CutRed; var F = GuitarElementType.FillRed;
            return new List<GuitarDefinition>
            {
                Make("simple", 1000, 500, 100, El(T), El(O), El(P)),
                Make(RefProgram.CodeLower, 1000, 500, 100, El(S), El(C), El(F), El(G), El(T), El(O), El(P)),
                Make("Doster", 1000, 100, 100, El(T), El(T, true), El(O)),
                Make("Dosras", 1000, 100, 100, El(G), El(G, true), El(O)),
                Make("colombia", 1000, 500, 100, El(C), El(F), El(G), El(T), El(O)),
                Make("chile", 1000, 500, 500, El(S), El(C), El(F), El(G), El(T), El(O)),
            };
        }

        public const string LegacyLongitudinalName = "IMTerra-longitudinal", LegacyCrossName = "IMTerra-transversal";

        /// <summary>Guitarras propias de IM-Terra que reproducen el dibujo que ya hacían <c>ITPERLON</c> (cotas, distancias y parciales) e <c>ITTRADIBUJAR</c> (distancias, cota y códigos).</summary>
        public static IList<GuitarDefinition> LegacyTemplates()
        {
            var lon = Make(LegacyLongitudinalName, 1000, 1000, 100, El(GuitarElementType.Terrain), El(GuitarElementType.OriginDistance), El(GuitarElementType.PartialDistance));
            lon.Legacy = "longitudinal";
            var cross = Make(LegacyCrossName, 1000, 1000, 100, El(GuitarElementType.OriginDistance), El(GuitarElementType.Terrain), El(GuitarElementType.Codes));
            cross.Elements[0].Title = "Distancias"; cross.Elements[1].Title = "Cota Terreno"; cross.Elements[2].Title = "Códigos";   // los títulos de el programa de referencia en transversales [APP §44.1]
            cross.Legacy = "transversal";
            return new List<GuitarDefinition> { lon, cross };
        }

        /// <summary>Todas las plantillas: las dos propias y las de el programa de referencia.</summary>
        public static IList<GuitarDefinition> AllTemplates() { return LegacyTemplates().Concat(Templates()).ToList(); }

        public static GuitarDefinition Template(string name)
        {
            return AllTemplates().FirstOrDefault(g => string.Equals(g.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }
}
