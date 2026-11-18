using IMTerra.Cad;

namespace IMTerra.UI
{
    /// <summary>
    /// Sustituto de la cinta de AutoCAD (que usa <c>Autodesk.Windows</c>) en la etapa completa de otras plataformas:
    /// de momento no crea ningún acceso gráfico; los comandos <c>IT...</c> se escriben en la línea de comandos
    /// (<c>ITAYUDA</c> los lista). Spec 012, T5 sustituirá esto por la cinta, el menú o la paleta de cada plataforma.
    /// </summary>
    public static class RibbonBuilder
    {
        public static void Init()
        {
            CadUtil.Msg("IM-Terra: en esta plataforma aún no hay cinta ni menú; escriba los comandos IT... (ITAYUDA los lista).");
        }
    }
}
