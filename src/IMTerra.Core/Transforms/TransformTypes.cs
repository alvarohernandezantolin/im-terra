using System;

namespace IMTerra.Core
{
    /// <summary>Método de una transformación de coordenadas local (spec 024).</summary>
    public enum TransformMethod
    {
        Translation2D,
        Helmert2D,
        Affine2D,
        Projective2D,
        Translation3D,
        Helmert3D,
        /// <summary>Helmert 2D con desplazamiento vertical (2D+1D).</summary>
        Helmert2DVertical,
        /// <summary>Helmert 2D con desplazamiento vertical y pendientes (2D+1D).</summary>
        Helmert2DVerticalSlopes
    }

    /// <summary>Qué coordenadas de un par intervienen: X,Y,Z (3D), solo X,Y (H) o solo Z (V).</summary>
    public enum ControlUse { Full, Horizontal, Vertical }

    /// <summary>Par de puntos de control (origen → destino) con sus residuos tras el ajuste.</summary>
    public sealed class ControlPair
    {
        public string Name = "";
        public XYZ Source, Target;
        public bool Used = true;
        public ControlUse Control = ControlUse.Full;
        /// <summary>Residuos destino − calculado (NaN si el par no tiene esa componente).</summary>
        public double ResX = double.NaN, ResY = double.NaN, ResZ = double.NaN;

        public ControlPair() { }

        public ControlPair(string name, XYZ source, XYZ target, ControlUse control = ControlUse.Full, bool used = true)
        {
            Name = name ?? ""; Source = source; Target = target; Control = control; Used = used;
        }

        public ControlPair Swapped()
        {
            return new ControlPair(Name, Target, Source, Control, Used);
        }
    }
}
