using System;
using System.IO;

namespace IMTerra.Core
{
    public static class SurfaceIO
    {
        public const string OpenFilter =
            "Superficies y mallas|*.sup;*.xml;*.mde;*.tif;*.tiff;*.asc|" +
            "Superficie MDT (*.sup)|*.sup|LandXML (*.xml)|*.xml|" +
            "Malla MDT (*.mde)|*.mde|GeoTIFF (*.tif;*.tiff)|*.tif;*.tiff|ESRI ASCII Grid (*.asc)|*.asc|Todos (*.*)|*.*";

        public static ISurface Load(string path)
        {
            if (!File.Exists(path)) throw new FileNotFoundException("No existe el fichero", path);
            switch (Path.GetExtension(path).ToLowerInvariant())
            {
                case ".sup": return SupFile.Read(path);
                case ".xml": return LandXml.Read(path);
                case ".mde":
                case ".tif":
                case ".tiff":
                case ".asc": return GridDem.Load(path);
                default: throw new NotSupportedException("Formato de superficie no soportado: " + Path.GetExtension(path));
            }
        }
    }
}
