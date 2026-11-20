using System;

namespace IMTerra.Core
{
    /// <summary>Método de cálculo de la cubicación entre dos superficies.</summary>
    public enum VolumeMethod
    {
        /// <summary>Por mallas, como el programa de referencia: celdas de cuatro nodos con la cota media.</summary>
        Grid = 0,
        /// <summary>Integral exacta de la diferencia entre dos triangulaciones.</summary>
        ExactTin = 1
    }

    /// <summary>Error de la cubicación (entradas no válidas, sin zona común, cancelación...). El mensaje va en castellano.</summary>
    public sealed class VolumeException : Exception
    {
        /// <summary>Verdadero si el cálculo se interrumpió a petición del usuario (no hay resultado parcial).</summary>
        public bool Cancelled { get; }

        public VolumeException(string message) : base(message) { }

        public VolumeException(string message, bool cancelled) : base(message) { Cancelled = cancelled; }
    }

    /// <summary>Parámetros de la cubicación entre dos superficies.</summary>
    public sealed class VolumeOptions
    {
        /// <summary>Número máximo de celdas que se aceptan en un cálculo (protege el tiempo, no la memoria).</summary>
        public const long MaxCells = 200000000L;

        public VolumeMethod Method = VolumeMethod.Grid;

        /// <summary>
        /// Dimensión de celda (m). NaN = sin indicar: se usa la de las mallas si las dos tienen la misma cuadrícula;
        /// en otro caso hay que indicarla.
        /// </summary>
        public double CellSize = double.NaN;

        /// <summary>Diferencia mínima de cotas (m): por debajo, la celda cuenta como «sin volumen».</summary>
        public double MinDifference = 0.010;

        /// <summary>Factor multiplicador del volumen de desmonte y del de terraplén (esponjamiento y compactación); 1 = sin efecto.</summary>
        public double CutFactor = 1.0, FillFactor = 1.0;

        /// <summary>Volumen inicial que se suma al de desmonte y al de terraplén, después de aplicar el factor.</summary>
        public double InitialCut = 0.0, InitialFill = 0.0;

        /// <summary>
        /// Filtro de cotas: una celda solo se evalúa si las cotas de sus cuatro nodos en la primera superficie están
        /// entre <see cref="ZMin"/> y <see cref="ZMax"/> (ambas incluidas). Las demás celdas no cuentan en nada.
        /// </summary>
        public bool UseZFilter;
        public double ZMin, ZMax;

        /// <summary>
        /// Contorno: anillos (polígonos) que limitan el cálculo; los anillos interiores son islas (regla par-impar).
        /// Una celda cuenta solo si sus cuatro nodos quedan dentro. Nulo o vacío = sin contorno.
        /// </summary>
        public System.Collections.Generic.List<System.Collections.Generic.List<XYZ>> Contour;

        /// <summary>
        /// Espesor de tierra vegetal (m), solo con contorno: la diferencia de cada celda se calcula con la primera superficie
        /// bajada ese espesor, y el volumen de tierra vegetal es el espesor por el área de las celdas evaluadas.
        /// </summary>
        public double TopsoilThickness = 0.0;

        /// <summary>
        /// Celdas parciales del borde (como la opción «Usar celdas parciales en contorno» de el programa de referencia, activa por defecto): entre
        /// dos triangulaciones, las celdas con solo algunos nodos dentro de la zona común también cuentan, con su área recortada
        /// a esa zona y la media de las cotas de sus nodos válidos. No se aplica con mallas, contorno ni filtro de cotas.
        /// </summary>
        public bool UsePartialBorderCells = true;

        /// <summary>Capas de volúmenes del desmonte y del terraplén (profundidad acumulada); vacías = sin reparto por capas.</summary>
        public System.Collections.Generic.List<VolumeLayer> CutLayers, FillLayers;

        /// <summary>Identificar zonas: regiones conexas de celdas con volumen (por lados), ordenadas por área decreciente.</summary>
        public bool IdentifyZones;
        /// <summary>Prefijo de los identificadores de zona («Vol» da Vol1, Vol2...).</summary>
        public string ZonePrefix = "Vol";
        /// <summary>Ignorar las zonas de área menor que <see cref="ZoneMinArea"/> (m²).</summary>
        public bool UseZoneMinArea;
        public double ZoneMinArea = 5.0;
        /// <summary>Separar desmonte y terraplén: una zona solo agrupa celdas del mismo tipo.</summary>
        public bool ZoneSeparate;

        /// <summary>Lanza <see cref="VolumeException"/> si algún valor no es admisible.</summary>
        public void Validate()
        {
            if (IdentifyZones)
            {
                if (string.IsNullOrWhiteSpace(ZonePrefix)) throw new VolumeException("Las zonas necesitan un prefijo de identificador.");
                if (UseZoneMinArea && (double.IsNaN(ZoneMinArea) || double.IsInfinity(ZoneMinArea) || ZoneMinArea < 0))
                    throw new VolumeException("El área mínima de las zonas debe ser un número mayor o igual que 0.");
            }
            ValidateLayers(CutLayers, "desmonte"); ValidateLayers(FillLayers, "terraplén");
            if (!IsFiniteNonNegative(TopsoilThickness))
                throw new VolumeException("El espesor de tierra vegetal debe ser un número mayor o igual que 0.");
            if (UseZFilter && (double.IsNaN(ZMin) || double.IsNaN(ZMax) || ZMin > ZMax))
                throw new VolumeException("El filtro de cotas no es válido: la cota mínima debe ser menor o igual que la máxima.");
            if (!IsFiniteNonNegative(CutFactor) || !IsFiniteNonNegative(FillFactor))
                throw new VolumeException("Los factores multiplicadores deben ser números mayores o iguales que 0.");
            if (double.IsNaN(InitialCut) || double.IsInfinity(InitialCut) || double.IsNaN(InitialFill) || double.IsInfinity(InitialFill))
                throw new VolumeException("Los volúmenes iniciales deben ser números finitos.");
            if (!double.IsNaN(CellSize) && (double.IsInfinity(CellSize) || CellSize <= 0))
                throw new VolumeException("La dimensión de celda debe ser un número mayor que 0.");
            if (double.IsNaN(MinDifference) || double.IsInfinity(MinDifference) || MinDifference < 0)
                throw new VolumeException("La diferencia mínima de cotas debe ser un número mayor o igual que 0.");
        }

        static bool IsFiniteNonNegative(double v) => !double.IsNaN(v) && !double.IsInfinity(v) && v >= 0;

        static void ValidateLayers(System.Collections.Generic.List<VolumeLayer> layers, string kind)
        {
            if (layers == null) return;
            var seen = new System.Collections.Generic.HashSet<double>();
            foreach (var l in layers)
            {
                if (l == null || string.IsNullOrWhiteSpace(l.Name))
                    throw new VolumeException("Una capa de volúmenes del " + kind + " no tiene nombre.");
                if (double.IsNaN(l.Depth) || double.IsInfinity(l.Depth) || l.Depth <= 0)
                    throw new VolumeException("La capa de volúmenes «" + l.Name + "» del " + kind + " necesita una profundidad mayor que 0.");
                if (!seen.Add(l.Depth))
                    throw new VolumeException("Dos capas de volúmenes del " + kind + " tienen la misma profundidad (" + l.Depth.ToString(System.Globalization.CultureInfo.InvariantCulture) + " m).");
            }
        }
    }
}
