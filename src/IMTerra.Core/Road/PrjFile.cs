using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Xml;
using System.Xml.Linq;

namespace IMTerra.Core
{
    /// <summary>Un fichero que agrupa el proyecto (elemento <c>Elemento</c> del .PRJ).</summary>
    public sealed class PrjElement
    {
        /// <summary>Ruta del fichero tal cual aparece en el proyecto, relativa a la carpeta del .PRJ (con subcarpetas si las hay).</summary>
        public string File;
        public string Description = "";
        /// <summary>Marca «obsoleto» de el programa de referencia (se desconoce cuándo la cambia).</summary>
        public bool Obsolete;
        public bool Expanded;
        /// <summary>Ficheros sobre los que influye este (se recalculan si cambia).</summary>
        public readonly List<string> Influences = new List<string>();
        /// <summary>Ficheros de los que depende este.</summary>
        public readonly List<string> Dependencies = new List<string>();
    }

    public sealed class PrjParameter
    {
        public string Name;
        public string Value;
    }

    /// <summary>Contenido de un proyecto de el programa de referencia (.PRJ, XML). Solo lectura (spec 020).</summary>
    public sealed class PrjDocument
    {
        public string FileName;
        public readonly List<PrjElement> Elements = new List<PrjElement>();
        public readonly List<PrjParameter> Parameters = new List<PrjParameter>();
        /// <summary>Valor de <c>TabIndex</c> (pestaña activa del panel de proyecto); 0 si no aparece.</summary>
        public int TabIndex;
        public readonly List<RoadIssue> Issues = new List<RoadIssue>();

        /// <summary>Ruta completa de un fichero del proyecto: relativa a la carpeta del .PRJ si se conoce; si no, la ruta tal cual.</summary>
        public string FullPath(PrjElement element)
        {
            string dir = string.IsNullOrEmpty(FileName) ? "" : Path.GetDirectoryName(FileName);
            return string.IsNullOrEmpty(dir) ? element.File : Path.Combine(dir, element.File);
        }
    }

    /// <summary>
    /// Lectura de proyectos .PRJ de el programa de referencia. Es XML; se procesa con el DTD prohibido y sin resolver recursos externos (el fichero puede
    /// venir de terceros). Otros ficheros con la misma extensión (p. ej. la proyección de un shapefile) se rechazan con un error claro.
    /// </summary>
    public static class PrjFile
    {
        const string NotProject = "no es un proyecto de REF";

        public static PrjDocument Read(string path)
        {
            byte[] bytes = System.IO.File.ReadAllBytes(path);
            if (bytes.Length == 0) throw new RoadFormatException(path, 0, "el fichero está vacío");
            RequireXml(bytes, path);
            using (var ms = new MemoryStream(bytes))
            using (var reader = XmlReader.Create(ms, Settings()))
                return Load(reader, path);
        }

        public static PrjDocument Parse(string text, string fileName)
        {
            if (string.IsNullOrWhiteSpace(text)) throw new RoadFormatException(fileName, 0, "el fichero está vacío");
            if (FirstNonSpace(text) != '<') throw new RoadFormatException(fileName, 0, NotProject + " (no es XML; ¿es el fichero de proyección de un shapefile?)");
            using (var sr = new StringReader(text))
            using (var reader = XmlReader.Create(sr, Settings()))
                return Load(reader, fileName);
        }

        static XmlReaderSettings Settings()
        {
            return new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, IgnoreComments = true };
        }

        static char FirstNonSpace(string s)
        {
            foreach (char c in s) if (!char.IsWhiteSpace(c) && c != '﻿') return c;
            return '\0';
        }

        static void RequireXml(byte[] bytes, string path)
        {
            int i = 0;
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) i = 3;
            while (i < bytes.Length && (bytes[i] == ' ' || bytes[i] == '\t' || bytes[i] == '\r' || bytes[i] == '\n')) i++;
            if (i >= bytes.Length || bytes[i] != '<')
                throw new RoadFormatException(path, 0, NotProject + " (no es XML; ¿es el fichero de proyección de un shapefile?)");
        }

        static PrjDocument Load(XmlReader reader, string fileName)
        {
            XDocument x;
            try { x = XDocument.Load(reader, LoadOptions.SetLineInfo); }
            catch (XmlException e)
            {
                string msg = e.Message.IndexOf("DTD", StringComparison.OrdinalIgnoreCase) >= 0
                    ? "contiene una declaración DTD, que no se admite en un proyecto"
                    : "XML mal formado: " + e.Message;
                throw new RoadFormatException(fileName, e.LineNumber, msg);
            }
            XElement root = x.Root;
            if (root == null || root.Name.LocalName != RefProgram.ProjectRoot) throw new RoadFormatException(fileName, 0, NotProject + " (el elemento raíz no es " + RefProgram.ProjectRoot + ")");
            var doc = new PrjDocument { FileName = fileName };
            foreach (XElement e in root.Elements())
            {
                int line = ((IXmlLineInfo)e).HasLineInfo() ? ((IXmlLineInfo)e).LineNumber : 0;
                switch (e.Name.LocalName)
                {
                    case "Elemento":
                        doc.Elements.Add(ReadElement(e, doc, fileName, line));
                        break;
                    case "Parametro":
                        doc.Parameters.Add(new PrjParameter { Name = (string)e.Attribute("Nombre") ?? "", Value = (string)e.Attribute("Valor") ?? "" });
                        break;
                    case "TabIndex":
                        int tab;
                        if (int.TryParse(e.Value.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out tab)) doc.TabIndex = tab;
                        else doc.Issues.Add(new RoadIssue(fileName, line, "TabIndex no es un número entero: '" + e.Value + "'"));
                        break;
                    case "Categorias":
                        break; // 12 valores lógicos cuyo significado no consta: se ignoran sin aviso
                    default:
                        doc.Issues.Add(new RoadIssue(fileName, line, "elemento desconocido en el proyecto: <" + e.Name.LocalName + ">"));
                        break;
                }
            }
            return doc;
        }

        static PrjElement ReadElement(XElement e, PrjDocument doc, string fileName, int line)
        {
            string file = (string)e.Attribute("Fichero");
            if (string.IsNullOrEmpty(file)) throw new RoadFormatException(fileName, line, "un elemento del proyecto no tiene el atributo Fichero");
            var r = new PrjElement { File = file, Description = (string)e.Attribute("Descripcion") ?? "" };
            r.Obsolete = ReadBool(e, "Obsoleto", doc, fileName, line);
            r.Expanded = ReadBool(e, "Expandido", doc, fileName, line);
            foreach (XElement c in e.Elements())
            {
                if (c.Name.LocalName == "Influencias") r.Influences.Add(c.Value);
                else if (c.Name.LocalName == "Dependencias") r.Dependencies.Add(c.Value);
                else doc.Issues.Add(new RoadIssue(fileName, line, "elemento desconocido dentro de «" + file + "»: <" + c.Name.LocalName + ">"));
            }
            return r;
        }

        static bool ReadBool(XElement e, string attr, PrjDocument doc, string fileName, int line)
        {
            string v = (string)e.Attribute(attr);
            if (v == null) return false;
            if (v == "true") return true;
            if (v == "false") return false;
            doc.Issues.Add(new RoadIssue(fileName, line, "valor lógico no reconocido en " + attr + ": '" + v + "'"));
            return false;
        }
    }
}
