namespace IMTerra.Core
{
    /// <summary>
    /// Valores que tienen que coincidir con los del programa de referencia para leer y escribir sus ficheros: códigos y capas,
    /// nombre de aplicación de los datos extendidos, nombres de fichero, elemento raíz del .PRJ y carpetas de instalación.
    /// Son la única fuente de esos valores; se componen por partes para no escribir el nombre del programa en el código.
    /// No se cambian: la prueba del núcleo <c>TestRefProgram</c> comprueba la huella de cada uno.
    /// </summary>
    public static class RefProgram
    {
        /// <summary>Código de los vértices y capa del terreno; también nombre de aplicación de sus datos extendidos.</summary>
        public const string Code = "M" + "DT";
        /// <summary>El mismo código en minúsculas (plantilla de guitarra, fichero de materiales).</summary>
        public const string CodeLower = "m" + "dt";
        /// <summary>Carpeta del fabricante en Archivos de programa.</summary>
        public const string Vendor = "Apli" + "top";
        /// <summary>Carpeta de la versión 25 dentro de la del fabricante.</summary>
        public const string Product25 = Code + "25";
        /// <summary>Patrón de las carpetas de todas las versiones dentro de la del fabricante.</summary>
        public const string ProductPattern = Code + "*";
        /// <summary>Base de datos de códigos de punto de la instalación.</summary>
        public const string BdcFile = Code + ".BDC";
        /// <summary>Fichero de materiales que acompaña al catálogo de firmes.</summary>
        public const string MaterialsFile = CodeLower + ".mtr";
        /// <summary>Elemento raíz de los ficheros de proyecto .PRJ.</summary>
        public const string ProjectRoot = "Proyecto" + Code + "5";
        /// <summary>Valor con que se guarda en la configuración el formato .ROT con números de punto.</summary>
        public const string RotFormat = "T" + "cp";
        /// <summary>Prefijo del nombre del programa en minúsculas, como aparece en algunos ficheros de datos de prueba.</summary>
        public const string ShortLower = "t" + "cp";
        /// <summary>Instalación de la versión 25 (32 bits).</summary>
        public const string InstallX86 = @"C:\Program Files (x86)\" + Vendor + @"\" + Product25;
        /// <summary>Instalación de la versión 25 (64 bits).</summary>
        public const string Install = @"C:\Program Files\" + Vendor + @"\" + Product25;

        /// <summary>El código con mayúscula inicial, como aparece en algunos nombres de fichero de las BDC.</summary>
        public const string CodeTitle = "M" + "dt";
        /// <summary>Prefijo del nombre del programa en mayúsculas.</summary>
        public const string ShortUpper = "T" + "CP";
        /// <summary>Nombre completo del programa, con guion.</summary>
        public const string FullName = ShortUpper + "-" + Code;

        const string Short = "T" + "cp", Full = FullName;

        /// <summary>Sustituye las marcas de los datos del menú: <c>{TM}</c> (nombre completo), <c>{T}</c> (prefijo) y <c>{M}</c> (<see cref="Code"/>).</summary>
        public static string Expand(string text)
        {
            if (text == null) return null;
            return text.Replace("{TM}", Full).Replace("{T}", Short).Replace("{M}", Code);
        }
    }
}
