namespace IMTerra.Core
{
    /// <summary>Clasificación de una celda: sin volumen, desmonte (la primera superficie por encima) o terraplén.</summary>
    public enum VolumeClass
    {
        None = 0,
        Cut = 1,
        Fill = 2
    }

    /// <summary>Una celda evaluada (para el detalle celda a celda y el mapa).</summary>
    public struct VolumeCell
    {
        /// <summary>Centro de la celda.</summary>
        public double X, Y;
        /// <summary>Cota media de la celda en la primera y en la segunda superficie.</summary>
        public double Z1, Z2;
        /// <summary>Diferencia de cotas (primera menos segunda, restando el espesor de tierra vegetal si lo hay); Z1 y Z2 son las cotas medias originales.</summary>
        public double Delta;
        public VolumeClass Class;
        /// <summary>Volumen de la celda (positivo) y área.</summary>
        public double Volume, Area;
    }

    /// <summary>Resultado de la cubicación: los siete valores y los datos del cálculo.</summary>
    public sealed class VolumeResult
    {
        /// <summary>Volúmenes finales de desmonte y de terraplén (calculado × factor + inicial).</summary>
        public double Cut, Fill;
        /// <summary>Volúmenes calculados, antes de aplicar factores y volúmenes iniciales.</summary>
        public double CutRaw, FillRaw;
        public double TopsoilVolume;
        public double CutArea, FillArea, NoVolumeArea;

        /// <summary>Desmonte menos terraplén.</summary>
        public double Difference => Cut - Fill;

        /// <summary>Reparto por capas de volúmenes (con el factor) y lo que queda por debajo de la última capa.</summary>
        public System.Collections.Generic.List<VolumeLayerResult> CutLayers = new System.Collections.Generic.List<VolumeLayerResult>();
        public System.Collections.Generic.List<VolumeLayerResult> FillLayers = new System.Collections.Generic.List<VolumeLayerResult>();
        public double CutRest, FillRest;

        /// <summary>Zonas identificadas (por área decreciente) y número de zonas ignoradas por pequeñas.</summary>
        public System.Collections.Generic.List<VolumeZone> Zones = new System.Collections.Generic.List<VolumeZone>();
        public int ZonesIgnored;

        /// <summary>Mayor diferencia de cotas (en valor absoluto) de las celdas de desmonte y de las de terraplén; sirve para repartir los colores del mapa.</summary>
        public double MaxCutDelta, MaxFillDelta;

        public VolumeMethod Method;
        public double CellSize;
        /// <summary>Alto de celda (m); igual que <see cref="CellSize"/> salvo en mallas con celdas rectangulares.</summary>
        public double CellHeight;
        /// <summary>Celdas evaluadas (con las cuatro cotas en las dos superficies).</summary>
        public long CellsEvaluated;
    }
}
