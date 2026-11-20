using System;

namespace IMTerra.Core
{
    // Alineaciones tipadas que el programa de referencia guarda tras los elementos de un .EJE para poder seguir editándolas (spec 020, RF-2).
    // Los códigos y el orden de campos se observaron en la ventana «Calcular Alineaciones» de el programa de referencia (Funciones_probadas §15).
    // Aquí solo se leen y se escriben; calcular o resolver alineaciones queda fuera de esta spec.

    /// <summary>Código 10: alineación fija definida por dos puntos y un radio (radio 0 = recta), con clotoides de entrada y de salida.</summary>
    public sealed class EjeFixedAlignment : EjeAlignment
    {
        public double X1, Y1, X2, Y2;
        /// <summary>Radio con signo (m); 0 = recta.</summary>
        public double Radius;
        /// <summary>Parámetro de la clotoide de entrada.</summary>
        public double A1;
        /// <summary>Parámetro de la clotoide de salida.</summary>
        public double A2;
        /// <summary>Retranqueo (m).</summary>
        public double Offset;
        public EjeFixedAlignment() { Code = 10; }
    }

    /// <summary>Código 20: alineación móvil (se ajusta a la anterior y a la siguiente).</summary>
    public sealed class EjeMovableAlignment : EjeAlignment
    {
        public double Radius, A1, A2;
        public EjeMovableAlignment() { Code = 20; }
    }

    /// <summary>Código 30: alineación giratoria (pasa por un punto fijo).</summary>
    public sealed class EjeRotatingAlignment : EjeAlignment
    {
        /// <summary>Punto de paso.</summary>
        public double X, Y;
        public double Radius, A1, A2;
        /// <summary>Distancia al punto de paso (m).</summary>
        public double Distance;
        public EjeRotatingAlignment() { Code = 30; }
    }
}
