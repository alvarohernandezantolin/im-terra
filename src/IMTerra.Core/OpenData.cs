using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Xml;

namespace IMTerra.Core
{
    /// <summary>Elemento descargado de un servicio de datos abiertos (edificio, parcela, eje de vial).</summary>
    public sealed class OpenFeature
    {
        public string Id;
        /// <summary>Anillos (polígonos: el primero es el exterior) o líneas.</summary>
        public List<List<XYZ>> Parts = new List<List<XYZ>>();
        public bool Closed;
        public Dictionary<string, string> Attributes = new Dictionary<string, string>();
    }

    /// <summary>
    /// Descarga de datos abiertos por WFS INSPIRE: edificios y parcelas del Catastro y ejes de carreteras
    /// y caminos del IGN. Coordenadas ETRS89 / UTM (EPSG 25829, 25830 o 25831), como los planos.
    /// </summary>
    public static class OpenData
    {
        public const string CatastroBuildings = "https://ovc.catastro.meh.es/INSPIRE/wfsBU.aspx";
        public const string CatastroParcels = "https://ovc.catastro.meh.es/INSPIRE/wfsCP.aspx";
        public const string IgnTransport = "https://servicios.idee.es/wfs-inspire/transportes";

        static readonly CultureInfo CI = CultureInfo.InvariantCulture;

        /// <summary>Petición HTTP (TLS 1.2) con tiempo máximo; devuelve el texto de la respuesta.</summary>
        public static string Get(string url, int timeoutMs = 180000)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Timeout = timeoutMs;
            req.ReadWriteTimeout = timeoutMs;
            req.UserAgent = "IM-Terra";
            req.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var s = resp.GetResponseStream())
            using (var r = new StreamReader(s, Encoding.UTF8))
                return r.ReadToEnd();
        }

        static string Bbox(Bounds2 b) => string.Format(CI, "{0:F2},{1:F2},{2:F2},{3:F2}", b.MinX, b.MinY, b.MaxX, b.MaxY);

        public static string CatastroUrl(string service, string typeName, Bounds2 b, int epsg) =>
            string.Format(CI, "{0}?service=WFS&version=2.0.0&request=GetFeature&typeNames={1}&srsName=EPSG::{2}&bbox={3},EPSG::{2}",
                service, typeName, epsg, Bbox(b));

        public static string IgnUrl(Bounds2 b, int epsg) =>
            string.Format(CI, "{0}?service=WFS&version=2.0.0&request=GetFeature&typeNames=tn-ro:RoadLink&srsName=EPSG:{1}&bbox={2},EPSG:{1}&count=5000",
                IgnTransport, epsg, Bbox(b));

        /// <summary>Divide la zona en teselas (el Catastro limita la extensión de cada petición).</summary>
        public static List<Bounds2> Tiles(Bounds2 b, double size)
        {
            var res = new List<Bounds2>();
            for (double x = b.MinX; x < b.MaxX; x += size)
                for (double y = b.MinY; y < b.MaxY; y += size)
                    res.Add(new Bounds2 { MinX = x, MinY = y, MaxX = Math.Min(b.MaxX, x + size), MaxY = Math.Min(b.MaxY, y + size) });
            return res;
        }

        /// <summary>Edificios del Catastro (huella en planta).</summary>
        public static List<OpenFeature> Buildings(Bounds2 b, int epsg, Action<string> log = null) =>
            Download(b, epsg, t => CatastroUrl(CatastroBuildings, "BU:Building", t, epsg), "Building", true, 400, log);

        /// <summary>Parcelas catastrales.</summary>
        public static List<OpenFeature> Parcels(Bounds2 b, int epsg, Action<string> log = null) =>
            Download(b, epsg, t => CatastroUrl(CatastroParcels, "CP:CadastralParcel", t, epsg), "CadastralParcel", true, 400, log);

        /// <summary>Ejes de carreteras y caminos del IGN.</summary>
        public static List<OpenFeature> Roads(Bounds2 b, int epsg, Action<string> log = null) =>
            Download(b, epsg, t => IgnUrl(t, epsg), "RoadLink", false, 5000, log);

        static List<OpenFeature> Download(Bounds2 b, int epsg, Func<Bounds2, string> url, string element, bool closed, double tile, Action<string> log)
        {
            var res = new Dictionary<string, OpenFeature>();
            var tiles = Tiles(b, tile);
            var xmls = new string[tiles.Count];
            int done = 0;
            // El servicio es lento en zonas urbanas densas: varias teselas a la vez
            System.Threading.Tasks.Parallel.For(0, tiles.Count, new System.Threading.Tasks.ParallelOptions { MaxDegreeOfParallelism = 3 }, i =>
            {
                xmls[i] = Get(url(tiles[i]));
                int n = System.Threading.Interlocked.Increment(ref done);
                if (tiles.Count > 1) log?.Invoke(string.Format("  {0}/{1} teselas descargadas", n, tiles.Count));
            });
            foreach (var xml in xmls)
            {
                if (xml.IndexOf("ExceptionReport", StringComparison.OrdinalIgnoreCase) >= 0 && xml.IndexOf(element, StringComparison.Ordinal) < 0)
                    throw new InvalidOperationException("El servicio ha devuelto un error: " + Excerpt(xml));
                // Los elementos que cruzan el borde de una tesela llegan repetidos: se quedan una vez
                foreach (var f in Parse(xml, element, closed)) if (!res.ContainsKey(f.Id)) res[f.Id] = f;
            }
            return res.Values.ToList();
        }

        static string Excerpt(string xml)
        {
            int i = xml.IndexOf("ExceptionText", StringComparison.OrdinalIgnoreCase);
            string s = i >= 0 ? xml.Substring(i, Math.Min(300, xml.Length - i)) : xml.Substring(0, Math.Min(300, xml.Length));
            return System.Text.RegularExpressions.Regex.Replace(s, "<[^>]+>", " ").Trim();
        }

        /// <summary>
        /// Lee los elementos GML con el nombre local dado: identificador (gml:id), geometría (todas las
        /// gml:posList / gml:pos de su interior: anillos o líneas) y atributos sencillos de texto.
        /// </summary>
        public static List<OpenFeature> Parse(string xml, string element, bool closed)
        {
            var res = new List<OpenFeature>();
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            foreach (XmlElement e in doc.GetElementsByTagName("*").OfType<XmlElement>().Where(x => x.LocalName == element).ToList())
            {
                var f = new OpenFeature { Closed = closed };
                f.Id = e.GetAttribute("id", "http://www.opengis.net/gml/3.2");
                if (string.IsNullOrEmpty(f.Id)) f.Id = e.Attributes.Cast<XmlAttribute>().FirstOrDefault(a => a.LocalName == "id")?.Value ?? Guid.NewGuid().ToString("N");
                foreach (XmlElement pl in e.GetElementsByTagName("*").OfType<XmlElement>().Where(x => x.LocalName == "posList"))
                {
                    int dim = 2;
                    var sd = pl.GetAttribute("srsDimension");
                    if (string.IsNullOrEmpty(sd)) sd = (pl.ParentNode as XmlElement)?.GetAttribute("srsDimension") ?? "";
                    if (int.TryParse(sd, out int d) && d >= 2) dim = d;
                    var pts = Coords(pl.InnerText, dim);
                    if (pts.Count >= 2) f.Parts.Add(pts);
                }
                if (f.Parts.Count == 0) continue;
                // Atributos: elementos hoja con texto (uso, plantas, referencia, nombre...)
                foreach (XmlElement a in e.GetElementsByTagName("*").OfType<XmlElement>())
                {
                    if (a.HasChildNodes && a.ChildNodes.Count == 1 && a.FirstChild is XmlText t && a.LocalName != "posList" && a.LocalName != "pos")
                    {
                        string v = t.Value.Trim();
                        if (v.Length > 0 && v.Length < 120 && !f.Attributes.ContainsKey(a.LocalName)) f.Attributes[a.LocalName] = v;
                    }
                    else if (a.HasAttribute("href", "http://www.w3.org/1999/xlink") && !f.Attributes.ContainsKey(a.LocalName))
                    {
                        string v = a.GetAttribute("href", "http://www.w3.org/1999/xlink");
                        int slash = v.LastIndexOfAny(new[] { '/', '#' });
                        if (slash >= 0 && slash < v.Length - 1) f.Attributes[a.LocalName] = v.Substring(slash + 1);
                    }
                }
                res.Add(f);
            }
            return res;
        }

        /// <summary>Coordenadas de un posList; si vienen como norte-este (Y X) se intercambian.</summary>
        public static List<XYZ> Coords(string text, int dim)
        {
            var v = text.Split((char[])null, StringSplitOptions.RemoveEmptyEntries).Select(s => double.Parse(s, CI)).ToArray();
            var pts = new List<XYZ>();
            for (int i = 0; i + dim - 1 < v.Length; i += dim) pts.Add(new XYZ(v[i], v[i + 1], dim > 2 ? v[i + 2] : 0));
            // En UTM el norte (≈ 4.000.000) es mucho mayor que el este (< 1.000.000)
            if (pts.Count > 0 && pts[0].X > 1e6 && pts[0].Y < 1e6)
                pts = pts.Select(p => new XYZ(p.Y, p.X, p.Z)).ToList();
            return pts;
        }
    }
}
