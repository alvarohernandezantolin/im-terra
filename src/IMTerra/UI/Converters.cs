using System;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Reflection;
using System.Windows.Forms;

namespace IMTerra.UI
{
    /// <summary>Muestra los booleanos como "Sí" / "No" en el PropertyGrid.</summary>
    public class SiNoConverter : BooleanConverter
    {
        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value is bool b) return b ? "Sí" : "No";
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                s = s.Trim();
                return s.StartsWith("S", StringComparison.OrdinalIgnoreCase) || s.Equals("True", StringComparison.OrdinalIgnoreCase);
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    /// <summary>Muestra los valores de un enumerado con el texto de su atributo [Description].</summary>
    public class EnumDisplayConverter : EnumConverter
    {
        public EnumDisplayConverter(Type type) : base(type) { }

        public static string Text(Enum v) => Display(v.GetType(), v);

        static string Display(Type t, object v)
        {
            string name = Enum.GetName(t, v);
            if (name == null) return v?.ToString();
            var d = t.GetField(name)?.GetCustomAttribute<DescriptionAttribute>();
            return d?.Description ?? name;
        }

        public override object ConvertTo(ITypeDescriptorContext context, CultureInfo culture, object value, Type destinationType)
        {
            if (destinationType == typeof(string) && value != null && value.GetType() == EnumType) return Display(EnumType, value);
            return base.ConvertTo(context, culture, value, destinationType);
        }

        public override object ConvertFrom(ITypeDescriptorContext context, CultureInfo culture, object value)
        {
            if (value is string s)
            {
                foreach (var v in Enum.GetValues(EnumType))
                    if (string.Equals(Display(EnumType, v), s, StringComparison.OrdinalIgnoreCase)) return v;
            }
            return base.ConvertFrom(context, culture, value);
        }
    }

    public static class GridUtil
    {
        /// <summary>Ancho de la columna de nombres del PropertyGrid (fracción del ancho total).</summary>
        public static void SetLabelColumn(PropertyGrid grid, double fraction)
        {
            try
            {
                var view = grid.Controls.Cast<Control>().FirstOrDefault(c => c.GetType().Name == "PropertyGridView");
                var m = view?.GetType().GetMethod("MoveSplitterTo", BindingFlags.NonPublic | BindingFlags.Instance);
                m?.Invoke(view, new object[] { (int)(grid.Width * fraction) });
            }
            catch { /* sólo estético */ }
        }
    }
}
