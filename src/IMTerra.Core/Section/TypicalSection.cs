using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Lados de la sección con talud: los dos, solo el izquierdo o solo el derecho.</summary>
    public enum SlopeSide { Both, Left, Right }

    /// <summary>Tipo de vector de plataforma: carril (código 30), arcén (45) o berma (48).</summary>
    public enum PlatformKind { Lane, Shoulder, Verge }

    /// <summary>Una capa de firme de un vector (spec 032b1, RF-1): nombre, abreviatura del material y espesor (m).</summary>
    public sealed class PavementLayer
    {
        public string Name = "", Material = "";
        public double Thickness;
        /// <summary>Unidades de obra asignadas a la capa (spec 032c, RF-4); null = ninguna.</summary>
        public WorkUnitAssignment Assignment;
        public PavementLayer() { }
        public PavementLayer(string name, string material, double thickness) { Name = name; Material = material; Thickness = thickness; }
    }

    /// <summary>Vector de la plataforma, de dentro hacia fuera: anchura horizontal y pendiente transversal (% , positiva si sube hacia fuera).</summary>
    public sealed class PlatformVector
    {
        public PlatformKind Kind;
        public double Dx;
        /// <summary>Pendiente por defecto (bombeo) en %: −2 baja un 2 % hacia fuera.</summary>
        public double SlopePercent;
        /// <summary>Toma el peralte del .PER (carril y arcén); la berma conserva su pendiente.</summary>
        public bool Superelevated;
        /// <summary>Capas de firme del vector, de arriba abajo (vacía = sin capas; la suma no supera el espesor del firme).</summary>
        public readonly List<PavementLayer> Layers = new List<PavementLayer>();
        /// <summary>Código de punto en el .TRA de el programa de referencia.</summary>
        public string Code { get { return Kind == PlatformKind.Lane ? "30" : Kind == PlatformKind.Shoulder ? "45" : "48"; } }
    }

    /// <summary>Fila de una tabla de taludes: a partir de esta altura (m) se usa este talud (x/y: metros horizontales por metro vertical).</summary>
    public sealed class SlopeRow
    {
        public double Height, Ratio;
        public SlopeRow() { }
        public SlopeRow(double height, double ratio) { Height = height; Ratio = ratio; }
    }

    /// <summary>Sección tipo de un vial (spec 007, RF-1): plataforma por vectores a cada lado, firme por pendiente y taludes de desmonte y terraplén.</summary>
    public sealed class TypicalSection
    {
        /// <summary>Vectores a la izquierda del eje, del eje hacia fuera.</summary>
        public readonly List<PlatformVector> Left = new List<PlatformVector>();
        public readonly List<PlatformVector> Right = new List<PlatformVector>();
        /// <summary>Espesor del firme bajo la rasante (m).</summary>
        public double FirmThickness = 0.4;
        /// <summary>Pendiente de la subrasante hacia fuera (%).</summary>
        public double SubgradePercent = 4;
        /// <summary>Talud del firme (x/y).</summary>
        public double FirmRatio = 1.5;
        public readonly List<SlopeRow> Cut = new List<SlopeRow> { new SlopeRow(0, 0.5) };
        public readonly List<SlopeRow> Fill = new List<SlopeRow> { new SlopeRow(0, 0.6666667) };
        /// <summary>Distancia horizontal máxima del talud al borde de la plataforma (m).</summary>
        public double MaxDistance = 60;
        /// <summary>Lados que llevan talud de desmonte y terraplén (spec 032d, RF-7: la bocina solo lo lleva en su lado exterior); por defecto los dos.</summary>
        public SlopeSide SlopeSides = SlopeSide.Both;
        /// <summary>Cuneta de cada lado, solo en desmonte (spec 038, RF-2): vértices desde el pie de firme hacia fuera; vacía = sin cuneta.</summary>
        public readonly List<DitchPoint> DitchLeft = new List<DitchPoint>();
        public readonly List<DitchPoint> DitchRight = new List<DitchPoint>();
        /// <summary>Geología (spec 038, RF-6): espesores de tierra y de tránsito desde el terreno hacia abajo; el resto del desmonte es roca (0 y 0 = todo roca).</summary>
        public double EarthThickness, TransitThickness;
        /// <summary>Espesor de tierra vegetal (m, spec 038, RF-6); 0 = sin tierra vegetal.</summary>
        public double TopsoilThickness;
        /// <summary>Altura del muro del borde exterior de la plataforma de cada lado (m, spec 038, RF-2; solo dato); 0 = sin muro.</summary>
        public double WallLeft, WallRight;

        /// <summary>Comprueba la sección: vectores con anchura positiva, firme y taludes válidos y tablas ordenadas por altura.</summary>
        /// <exception cref="ArgumentException">La sección no es coherente.</exception>
        public void Validate()
        {
            if (Left.Count == 0 && Right.Count == 0) throw new ArgumentException("La sección no tiene ningún vector de plataforma.");
            foreach (var side in new[] { Left, Right })
                foreach (var v in side)
                {
                    if (!(v.Dx > 0)) throw new ArgumentException("La anchura de cada vector debe ser positiva.");
                    if (double.IsNaN(v.SlopePercent) || Math.Abs(v.SlopePercent) >= 100) throw new ArgumentException("La pendiente de un vector debe estar entre −100 % y 100 %.");
                }
            if (!(FirmThickness >= 0)) throw new ArgumentException("El espesor del firme no puede ser negativo.");
            PavementCheck.Validate(this);
            if (!(FirmRatio > 0)) throw new ArgumentException("El talud del firme debe ser positivo.");
            if (!(SubgradePercent >= 0 && SubgradePercent < 100)) throw new ArgumentException("La pendiente de la subrasante debe estar entre 0 % y 100 %.");
            if (!(MaxDistance > 0)) throw new ArgumentException("La distancia máxima del talud debe ser positiva.");
            foreach (var table in new[] { Cut, Fill })
            {
                if (table.Count == 0) throw new ArgumentException("Falta la tabla de taludes de desmonte o terraplén.");
                for (int i = 0; i < table.Count; i++)
                {
                    if (!(table[i].Ratio > 0)) throw new ArgumentException("Cada talud debe ser positivo (x/y).");
                    if (i > 0 && !(table[i].Height > table[i - 1].Height)) throw new ArgumentException("Las alturas de la tabla de taludes deben crecer.");
                }
                if (table[0].Height > 0) throw new ArgumentException("La tabla de taludes debe empezar en la altura 0.");
            }
            foreach (var ditch in new[] { DitchLeft, DitchRight })
                for (int i = 0; i < ditch.Count; i++)
                {
                    if (double.IsNaN(ditch[i].Dx) || double.IsNaN(ditch[i].Dz) || double.IsInfinity(ditch[i].Dx) || double.IsInfinity(ditch[i].Dz)) throw new ArgumentException("La cuneta tiene un vértice no válido.");
                    if (!(ditch[i].Dx > (i > 0 ? ditch[i - 1].Dx : 0))) throw new ArgumentException("Los vértices de la cuneta deben alejarse del pie de firme (dx creciente y positivo).");
                }
            if (!(EarthThickness >= 0) || !(TransitThickness >= 0)) throw new ArgumentException("Los espesores de tierra y de tránsito no pueden ser negativos.");
            if (!(TopsoilThickness >= 0)) throw new ArgumentException("El espesor de tierra vegetal no puede ser negativo.");
            if (!(WallLeft >= 0) || !(WallRight >= 0)) throw new ArgumentException("La altura del muro no puede ser negativa.");
        }

        /// <summary>La sección de Solera (§34): berma 0,25, arcén 0,5 y carril 2 a cada lado.</summary>
        public static TypicalSection Solera()
        {
            var s = new TypicalSection();
            foreach (var side in new[] { s.Left, s.Right })
            {
                side.Add(new PlatformVector { Kind = PlatformKind.Lane, Dx = 2, SlopePercent = -2, Superelevated = true });
                side.Add(new PlatformVector { Kind = PlatformKind.Shoulder, Dx = 0.5, SlopePercent = -2, Superelevated = true });
                side.Add(new PlatformVector { Kind = PlatformKind.Verge, Dx = 0.25, SlopePercent = -4, Superelevated = false });
            }
            return s;
        }
    }

    /// <summary>Vértice de una cuneta (spec 038, RF-2): distancia horizontal hacia fuera y desnivel respecto al pie de firme (m).</summary>
    public sealed class DitchPoint
    {
        public double Dx, Dz;
        public DitchPoint() { }
        public DitchPoint(double dx, double dz) { Dx = dx; Dz = dz; }
    }

    /// <summary>Punto de una sección de proyecto: desplazamiento al eje (negativo a la izquierda), cota y código de el programa de referencia.</summary>
    public sealed class SectionPoint
    {
        public double Offset, Elevation;
        public string Code = "";
    }

    /// <summary>Sección de proyecto de un PK: puntos de izquierda a derecha y avisos.</summary>
    public sealed class ProjectSection
    {
        public double Pk;
        public readonly List<SectionPoint> Points = new List<SectionPoint>();
        public readonly List<string> Warnings = new List<string>();
    }
}
