using System;
using System.Globalization;
using System.IO;
using System.Text;

namespace IMTerra.Core
{
    /// <summary>
    /// Detalle celda a celda de la cubicación en CSV (separador «;», punto decimal, UTF-8 con BOM). Se escribe en un fichero
    /// temporal de la misma carpeta mientras se calcula y solo <see cref="Commit"/> lo coloca en su sitio: un cálculo
    /// cancelado o con error no deja ningún fichero. Se usa como visitante de <see cref="VolumeEngine.Compute(ISurface, ISurface, VolumeOptions, Action{VolumeCell})"/>.
    /// </summary>
    public sealed class VolumeDetailCsv : IDisposable
    {
        readonly string _path, _tmp;
        readonly bool _all, _overwrite;
        StreamWriter _w;
        bool _committed;

        /// <summary>Filas de datos escritas (sin la cabecera).</summary>
        public long Rows { get; private set; }

        /// <param name="includeNoVolume">Incluye también las celdas «sin volumen».</param>
        /// <param name="overwrite">Si el fichero existe y es falso, lanza <see cref="IOException"/> sin tocarlo (antes de calcular).</param>
        public VolumeDetailCsv(string path, bool includeNoVolume, bool overwrite)
        {
            if (string.IsNullOrEmpty(path)) throw new ArgumentException("Falta la ruta del fichero.", "path");
            _path = Path.GetFullPath(path); _all = includeNoVolume; _overwrite = overwrite;
            if (!overwrite && (File.Exists(_path) || Directory.Exists(_path)))
                throw new IOException("El fichero ya existe y no se ha pedido sobrescribirlo: " + _path);
            _tmp = Path.Combine(Path.GetDirectoryName(_path), "~" + Guid.NewGuid().ToString("N") + ".tmp");
            _w = new StreamWriter(_tmp, false, new UTF8Encoding(true)) { NewLine = "\r\n" };
            _w.WriteLine("X;Y;Cota 1;Cota 2;Diferencia;Desmonte;Terraplén");
        }

        static string F(double v) => (v == 0 ? 0.0 : v).ToString("F3", CultureInfo.InvariantCulture);

        /// <summary>Visitante de celdas: escribe la celda si tiene volumen (o todas, según lo pedido).</summary>
        public void Add(VolumeCell c)
        {
            if (_w == null) throw new ObjectDisposedException("VolumeDetailCsv");
            if (c.Class == VolumeClass.None && !_all) return;
            _w.Write(F(c.X)); _w.Write(';'); _w.Write(F(c.Y)); _w.Write(';'); _w.Write(F(c.Z1)); _w.Write(';'); _w.Write(F(c.Z2)); _w.Write(';');
            _w.Write(F(c.Delta)); _w.Write(';');
            _w.Write(F(c.Class == VolumeClass.Cut ? c.Volume : 0)); _w.Write(';'); _w.WriteLine(F(c.Class == VolumeClass.Fill ? c.Volume : 0));
            Rows++;
        }

        /// <summary>Cierra el fichero temporal y lo coloca en su destino (reemplazando el existente si se pidió).</summary>
        public void Commit()
        {
            if (_w == null) throw new ObjectDisposedException("VolumeDetailCsv");
            _w.Dispose(); _w = null;
            if (File.Exists(_path))
            {
                if (!_overwrite) throw new IOException("El fichero ya existe y no se ha pedido sobrescribirlo: " + _path);
                File.Replace(_tmp, _path, null);
            }
            else File.Move(_tmp, _path);
            _committed = true;
        }

        public void Dispose()
        {
            if (_w != null) { _w.Dispose(); _w = null; }
            if (!_committed)
            {
                try { File.Delete(_tmp); } catch (IOException) { } catch (UnauthorizedAccessException) { }
            }
        }
    }
}
