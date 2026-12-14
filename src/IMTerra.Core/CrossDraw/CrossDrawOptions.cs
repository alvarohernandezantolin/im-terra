using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Sentido de la matriz: normal (perfil 1 arriba) o invertido (perfil 1 abajo) [APP §44.3].</summary>
    public enum DrawOrder { Normal, Inverted }

    /// <summary>Marcas de la guitarra: una por vértice (valor por defecto observado) o a intervalo [APP §44.1, §44.7].</summary>
    public enum GuitarMarks { PerVertex, Interval }

    /// <summary>Rejilla o regla vertical de cada perfil [APP §44.3].</summary>
    public enum DrawGrid { None, Grid, Ruler }

    /// <summary>Posición de los textos del perfil [REF §3.22.2].</summary>
    public enum TextMode { Individual, Grouped }

    /// <summary>
    /// Opciones del dibujo de transversales (spec 034b, RF-1 a RF-5). Los valores por defecto son los observados en el programa de referencia
    /// (<c>Funciones_probadas.md</c> §41.2 y §44) con <c>Solera8.TRA</c>.
    /// </summary>
    public class CrossDrawOptions
    {
        // Rango y matriz (RF-1)
        public double PkStart = 0;
        /// <summary>0 = hasta el último perfil.</summary>
        public double PkEnd = 0;
        /// <summary>0 = propuesta automática (regla propia, <see cref="CrossLayout.ProposeGrid"/>).</summary>
        public int Rows = 0, Columns = 0;
        /// <summary>0 = automática a partir del perfil más ancho (<see cref="CrossLayout.CellLengthFor"/>).</summary>
        public double CellLength = 0;
        public double CellHeight = 70;
        public double TextHeight = 1.5;
        public double HScale = 1000, VScale = 1000;
        /// <summary>Vacío = «Perfiles».</summary>
        public string Title = "";
        public DrawOrder Order = DrawOrder.Normal;
        /// <summary>Prefijo de las capas («PERTRAN-TERRENO», …); configurable para no mezclar con <c>ITPERTRANS</c> [hueco 7].</summary>
        public string LayerPrefix = "PERTRAN";

        // Textos (RF-3)
        public bool ShowProfileNumber = true, ShowPk = true, ShowTerrainElevation = true, ShowPartialDistance = false;
        public string ProfileNumberPrefix = "Perfil nº ", PkPrefix = "P.K.=", TerrainPrefix = "Zt=", PartialPrefix = "DP=";
        public int TextDecimals = 3;
        /// <summary>Decimales de «Zt=» y de «Esv=»; negativo = los de <see cref="TextDecimals"/> (en el segundo dibujo de §48.2 el programa de referencia escribió «Zt=1233.8» con el PK a tres decimales).</summary>
        public int TerrainDecimals = -1;
        /// <summary>Rotular el esviaje de cada corte («Esv=20.0»; casilla «Esviaje» de Elementos para los .TRE; spec 037a, RF-7).</summary>
        public bool ShowSkew;
        /// <summary>Disposición del dibujo de un .TRE (cuadro «Dibujo de Perfiles Transversales Esviados»): guitarra y «Zt=» en las posiciones de el programa de referencia para esviados (§48.2).</summary>
        public bool SkewLayout;
        public string SkewPrefix = "Esv=";

        // Elementos sobre el perfil (RF-4)
        public bool ElevationsOnProfile, DistancesOnProfile, SlopesOnProfile;
        public int ProfileDecimals = 2;
        public bool VerticalProfileTexts;
        public bool CircleMarks;

        // Guitarra (RF-2, RF-3)
        public bool Guitar = true;
        /// <summary>Guitarra definida (spec 035): <c>null</c> = las tres filas fijas de siempre (distancias, cota de terreno y códigos, según <c>GuitarDistances</c>…).</summary>
        public GuitarDefinition GuitarDef;
        public GuitarMarks Marks = GuitarMarks.PerVertex;
        public double MarkInterval = 20;
        public double ElementInterval = 8;
        public double OverlapControl = 0;
        public bool GuitarDistances = true, GuitarElevations = true, GuitarCodes = true;
        public bool GuitarVertical = true;
        public bool GuitarOnTerrain;
        public bool GuitarReferenceLines;

        // Avanzadas (RF-5)
        public DrawGrid Grid = DrawGrid.None;
        public int GridDivisionsH = 5, GridDivisionsV = 5;
        public TextMode TextPlacement = TextMode.Individual;
        public string TextStyle = "STANDARD";

        // Capas de firme (spec 032b2, RF-6): función opcional PK → líneas de separación de capas (desplazamiento al eje y cota); null = no se dibujan. No se guarda en config.xml.
        public Func<double, List<LayerSegment>> LayerLines;
        /// <summary>Capa de las líneas de capa (fija en el programa de referencia: no lleva el prefijo de las demás) [APP §49.2].</summary>
        public const string LayerLinesLayerName = "CAPASFIRME";

        public CrossDrawOptions Clone() { return (CrossDrawOptions)MemberwiseClone(); }
    }
}
