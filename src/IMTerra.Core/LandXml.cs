using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Xml;

namespace IMTerra.Core
{
    /// <summary>Lectura/escritura de superficies TIN en LandXML 1.2 (compatible con Civil 3D, el programa de referencia, etc.).</summary>
    public static class LandXml
    {
        const string Ns = "http://www.landxml.org/schema/LandXML-1.2";

        public static Tin Read(string path, string surfaceName = null)
        {
            var ci = CultureInfo.InvariantCulture;
            var idMap = new Dictionary<string, int>();
            var x = new List<double>();
            var y = new List<double>();
            var z = new List<double>();
            var tris = new List<int>();
            string name = null;
            bool inTarget = false, done = false;

            var settings = new XmlReaderSettings { IgnoreWhitespace = true, IgnoreComments = true, DtdProcessing = DtdProcessing.Ignore };
            using (var r = XmlReader.Create(path, settings))
            {
                r.Read();
                while (!done && !r.EOF)
                {
                    if (r.NodeType == XmlNodeType.Element)
                    {
                        switch (r.LocalName)
                        {
                            case "Surface":
                                {
                                    string n = r.GetAttribute("name");
                                    if (inTarget) break;
                                    if (surfaceName == null || string.Equals(n, surfaceName, StringComparison.OrdinalIgnoreCase))
                                    {
                                        inTarget = true;
                                        name = n;
                                    }
                                    break;
                                }
                            case "P":
                                if (inTarget)
                                {
                                    string id = r.GetAttribute("id");
                                    var parts = r.ReadElementContentAsString().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                                    if (parts.Length >= 3)
                                    {
                                        // LandXML: Norte Este Cota
                                        idMap[id ?? (x.Count + 1).ToString(ci)] = x.Count;
                                        y.Add(double.Parse(parts[0], ci));
                                        x.Add(double.Parse(parts[1], ci));
                                        z.Add(double.Parse(parts[2], ci));
                                    }
                                    continue;
                                }
                                break;
                            case "F":
                                if (inTarget)
                                {
                                    bool invisible = r.GetAttribute("i") == "1";
                                    var parts = r.ReadElementContentAsString().Split(new[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
                                    if (!invisible && parts.Length >= 3 &&
                                        idMap.TryGetValue(parts[0], out int a) && idMap.TryGetValue(parts[1], out int b) &&
                                        idMap.TryGetValue(parts[2], out int c))
                                    {
                                        tris.Add(a); tris.Add(b); tris.Add(c);
                                    }
                                    continue;
                                }
                                break;
                        }
                    }
                    else if (r.NodeType == XmlNodeType.EndElement && r.LocalName == "Surface" && inTarget)
                    {
                        done = true;
                    }
                    r.Read();
                }
            }
            if (x.Count == 0) throw new InvalidDataException("No se ha encontrado ninguna superficie TIN en el LandXML.");
            return new Tin(x.ToArray(), y.ToArray(), z.ToArray(), tris.ToArray())
            {
                Name = name ?? Path.GetFileNameWithoutExtension(path),
                SourcePath = path
            };
        }

        public static void Write(string path, Tin tin, string surfaceName)
        {
            var ci = CultureInfo.InvariantCulture;
            var s = new XmlWriterSettings { Indent = true, Encoding = new UTF8Encoding(false) };
            using (var w = XmlWriter.Create(path, s))
            {
                w.WriteStartDocument();
                w.WriteStartElement("LandXML", Ns);
                w.WriteAttributeString("version", "1.2");
                w.WriteAttributeString("date", DateTime.Now.ToString("yyyy-MM-dd", ci));
                w.WriteAttributeString("time", DateTime.Now.ToString("HH:mm:ss", ci));
                w.WriteStartElement("Units", Ns);
                w.WriteStartElement("Metric", Ns);
                w.WriteAttributeString("linearUnit", "meter");
                w.WriteAttributeString("areaUnit", "squareMeter");
                w.WriteAttributeString("volumeUnit", "cubicMeter");
                w.WriteAttributeString("angularUnit", "decimal degrees");
                w.WriteEndElement();
                w.WriteEndElement();
                w.WriteStartElement("Application", Ns);
                w.WriteAttributeString("name", "IM-Terra");
                w.WriteEndElement();
                w.WriteStartElement("Surfaces", Ns);
                w.WriteStartElement("Surface", Ns);
                w.WriteAttributeString("name", surfaceName ?? tin.Name ?? "Superficie");
                w.WriteStartElement("Definition", Ns);
                w.WriteAttributeString("surfType", "TIN");
                w.WriteStartElement("Pnts", Ns);
                for (int i = 0; i < tin.VertexCount; i++)
                {
                    w.WriteStartElement("P", Ns);
                    w.WriteAttributeString("id", (i + 1).ToString(ci));
                    w.WriteString(tin.Y[i].ToString("0.0####", ci) + " " + tin.X[i].ToString("0.0####", ci) + " " + tin.Z[i].ToString("0.0####", ci));
                    w.WriteEndElement();
                }
                w.WriteEndElement();
                w.WriteStartElement("Faces", Ns);
                for (int t = 0; t < tin.T.Length; t += 3)
                {
                    w.WriteStartElement("F", Ns);
                    // LandXML usa orden horario en planta: invertimos el orden antihorario interno
                    w.WriteString((tin.T[t] + 1).ToString(ci) + " " + (tin.T[t + 2] + 1).ToString(ci) + " " + (tin.T[t + 1] + 1).ToString(ci));
                    w.WriteEndElement();
                }
                w.WriteEndElement();
                w.WriteEndElement(); // Definition
                w.WriteEndElement(); // Surface
                w.WriteEndElement(); // Surfaces
                w.WriteEndElement(); // LandXML
                w.WriteEndDocument();
            }
        }
    }
}
