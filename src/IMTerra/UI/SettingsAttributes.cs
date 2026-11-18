using System;

namespace IMTerra.UI
{
    /// <summary>
    /// La opción sólo se puede editar cuando otra propiedad tiene alguno de los valores dados
    /// (p. ej. el intervalo de etiquetado sólo en modo automático). Varios atributos se combinan con Y.
    /// </summary>
    [AttributeUsage(AttributeTargets.Property, AllowMultiple = true)]
    public sealed class EnabledIfAttribute : Attribute
    {
        public string Property { get; }
        public object[] Values { get; }

        public EnabledIfAttribute(string property, params object[] values)
        {
            Property = property;
            Values = values == null || values.Length == 0 ? new object[] { true } : values;
        }
    }

    /// <summary>Límites del valor numérico en los diálogos (por defecto de 0 a 10.000.000).</summary>
    [AttributeUsage(AttributeTargets.Property)]
    public sealed class LimitsAttribute : Attribute
    {
        public double Min { get; }
        public double Max { get; }

        public LimitsAttribute(double min, double max)
        {
            Min = min;
            Max = max;
        }
    }
}
