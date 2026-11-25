using System;
using System.Collections.Generic;
using System.Globalization;

namespace IMTerra.Core
{
    /// <summary>
    /// Punto editable (spec 021): los datos de un punto de IM-Terra (nombre, X, Y, Z, código) más su capa y su nivel.
    /// El núcleo trabaja con estas copias y devuelve el resultado como <see cref="EditResult"/>; el CAD solo lo aplica.
    /// </summary>
    public class EditPoint
    {
        public string Name = "";
        public double X, Y;
        /// <summary>Cota; <c>NaN</c> si el punto no tiene.</summary>
        public double Z = double.NaN;
        public string Code = "";
        public string Layer = "";
        /// <summary>Nivel de el programa de referencia: 0 Por_defecto, 1 Relleno, 2 Rotura, 3 Información, 4 Replanteo (<see cref="Levels"/>).</summary>
        public int Level;
        /// <summary>Referencia opaca del llamante (por ejemplo, el identificador del objeto del CAD).</summary>
        public object Tag;

        public bool HasZ { get { return !double.IsNaN(Z); } }

        public EditPoint Clone() { return (EditPoint)MemberwiseClone(); }

        public static EditPoint From(PointRecord r, string layer = "", int level = 0, object tag = null)
        {
            return new EditPoint { Name = r.Name ?? "", X = r.X, Y = r.Y, Z = r.Z, Code = r.Code ?? "", Layer = layer ?? "", Level = level, Tag = tag };
        }

        public PointRecord ToRecord()
        {
            return new PointRecord { Name = Name, X = X, Y = Y, Z = Z, Code = Code };
        }

        public override string ToString()
        {
            return Name + " (" + X.ToString("0.###", CultureInfo.InvariantCulture) + ", " + Y.ToString("0.###", CultureInfo.InvariantCulture) + ", "
                + (HasZ ? Z.ToString("0.###", CultureInfo.InvariantCulture) : "-") + ") '" + Code + "' " + Layer + " n" + Level;
        }
    }

    /// <summary>
    /// Resultado de una operación de edición: no modifica los puntos de entrada. <see cref="Modified"/> trae las versiones
    /// nuevas (con el mismo <see cref="EditPoint.Tag"/>) de los puntos que cambian; <see cref="Erased"/> los puntos a borrar y
    /// <see cref="Added"/> los puntos nuevos. Solo se listan los puntos que de verdad cambian.
    /// </summary>
    public class EditResult
    {
        public List<EditPoint> Modified = new List<EditPoint>();
        public List<EditPoint> Erased = new List<EditPoint>();
        public List<EditPoint> Added = new List<EditPoint>();
        /// <summary>Capas distintas a las que van a parar los puntos modificados (para crearlas antes de aplicar).</summary>
        public List<string> Layers = new List<string>();
        public List<string> Info = new List<string>();
        public List<string> Warnings = new List<string>();
        /// <summary>Puntos que entraron en la operación.</summary>
        public int Selected;

        public bool IsEmpty { get { return Modified.Count == 0 && Erased.Count == 0 && Added.Count == 0; } }

        public void AddLayer(string layer)
        {
            if (string.IsNullOrEmpty(layer)) return;
            for (int i = 0; i < Layers.Count; i++)
                if (string.Equals(Layers[i], layer, StringComparison.OrdinalIgnoreCase)) return;
            Layers.Add(layer);
        }
    }
}
