using System;
using System.Collections.Generic;

namespace IMTerra.Core
{
    /// <summary>Opciones de «Convertir Longitudinal» (spec 034c, RF-1; Funciones_probadas §45.1).</summary>
    public sealed class LonConvOptions
    {
        /// <summary>Intervalo entre PK (m); 0 = solo los vértices del longitudinal.</summary>
        public double PkInterval = 10;
        /// <summary>Intervalo entre vértices del corte (m); 0 = solo los bordes y el eje.</summary>
        public double VertexInterval = 1;
        public double LeftWidth = 30, RightWidth = 30;
        /// <summary>Pendiente transversal en % (positiva = sube hacia fuera del eje).</summary>
        public double LeftSlope, RightSlope;
        /// <summary>Añade los vértices del longitudinal como PK de corte.</summary>
        public bool Singular = true;
        public string AxisCode = "Eje";
    }

    /// <summary>Opciones de «Convertir Puntos» (RF-2; §45.2).</summary>
    public sealed class PointsConvOptions
    {
        public double PkStart = 0, PkEnd = double.NaN;
        /// <summary>Anchura total del transversal (m): se admiten los puntos a menos de la mitad a cada lado del eje.</summary>
        public double Width = 50;
        /// <summary>Franja de regresión (m).</summary>
        public double Strip = 0.01;
        public double Interval = 10;
        public bool Singular = true;
        /// <summary>PK exactos (opción «Distancias»); se añaden a los del intervalo.</summary>
        public List<double> Distances;
    }

    /// <summary>Opciones de «Sección Sencilla» (RF-3; §45.3). Los PK son los del terreno.</summary>
    public sealed class SimpleSectionOptions
    {
        /// <summary>Cota fija del eje; se ignora si hay <see cref="Grade"/>.</summary>
        public double AxisElevation;
        /// <summary>Rasante de fichero (cota del eje = rasante + <see cref="GradeIncrement"/>).</summary>
        public RasDocument Grade;
        public double GradeIncrement;
        /// <summary>Peralte izquierdo y derecho en % (positivo sube hacia fuera); se ignoran si hay <see cref="Cant"/>.</summary>
        public double LeftCant, RightCant;
        public PerDocument Cant;
        /// <summary>Anchura de plataforma a cada lado.</summary>
        public double LeftPlatform = 4, RightPlatform = 4;
        /// <summary>Plataforma designada: pares (distancia, cota relativa al eje) de la polilínea; null = por anchuras.</summary>
        public List<KeyValuePair<double, double>> PlatformShape;
        /// <summary>Talud de desmonte y de terraplén (horizontal por vertical; en el programa de referencia y 1,5).</summary>
        public double CutSlope = 0.667, FillSlope = 1.5;
        public string AxisCode = "0", EdgeCode = "80", FillCode = "119", CutCode = "139";
    }

    /// <summary>Opciones de «Interpolar Cortes» (RF-4; §45.4).</summary>
    public sealed class CutInterpolateOptions
    {
        public double PkStart = double.NaN, PkEnd = double.NaN;
        public double Interval;
        /// <summary>PK concretos (opción «Distancias»).</summary>
        public List<double> Distances;
        public string Code = "Interpolado";
    }

    /// <summary>Opciones de «Convertir Perfiles en Planta» (RF-5; §45.7).</summary>
    public sealed class PlanConvOptions
    {
        public bool RoundPk = true;
        /// <summary>Añade un vértice en el cruce con el eje si la triangulación no lo da (el programa de referencia no lo añade).</summary>
        public bool AxisVertex;
        public double RoundStep = 0.5;
        /// <summary>Marca con el código <see cref="SkewCode"/> los cortes cuyo ángulo con la normal supera <see cref="SkewTolerance"/>.</summary>
        public bool Skewed;
        public double SkewTolerance = 1.0;
        public string Code = RefProgram.Code;
        /// <summary>Código de los vértices de un corte esviado; vacío = no se marca (el programa de referencia no lo escribió en planta_a, aunque «Considerar esviados» estaba marcado).</summary>
        public string SkewCode = "";
    }

    /// <summary>Una línea de corte en planta: extremo izquierdo y derecho.</summary>
    public sealed class PlanCut
    {
        public double X1, Y1, X2, Y2;
    }
}

namespace IMTerra.Core
{
    /// <summary>Un texto del dibujo (su punto de inserción y su contenido).</summary>
    public sealed class DrawnTextItem
    {
        public string Text = "";
        public double X, Y;
    }

    /// <summary>Entidades de otro software leídas por capas: polilíneas de terreno, textos de PK y de cota y líneas de eje (RF-6).</summary>
    public sealed class DrawnLayers
    {
        public List<IList<XYZ>> Terrain = new List<IList<XYZ>>();
        public List<DrawnTextItem> PkTexts = new List<DrawnTextItem>(), ZTexts = new List<DrawnTextItem>();
        /// <summary>Líneas de eje (se usa la X del primer extremo; verticales).</summary>
        public List<XYZ[]> Axes = new List<XYZ[]>();
    }

    /// <summary>Opciones de «Convertir Perfiles Dibujados» por capas (RF-6; manual §3.6).</summary>
    public sealed class DrawingConvOptions
    {
        public string PkPrefix = "P.K.=", ZPrefix = "Zt=";
        /// <summary>true: la cota del texto de cota es la del terreno en la intersección con el eje; false: la del punto fijo del eje a la altura <see cref="FixedY"/>.</summary>
        public bool ReferenceAtAxis = true;
        public double FixedY;
        /// <summary>Exageración vertical del dibujo (escala horizontal / vertical).</summary>
        public double VerticalFactor = 1;
    }
}
