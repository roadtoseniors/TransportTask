using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Text;

namespace TransportTask
{
    // Минимальный писатель .xlsx без сторонних библиотек.
    // Set(строка, столбец, значение) — строки и столбцы с 1; значение: string или int.
    public class XlsxWriter
    {
        private const string ContentTypes = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?><Types xmlns=""http://schemas.openxmlformats.org/package/2006/content-types""><Default Extension=""rels"" ContentType=""application/vnd.openxmlformats-package.relationships+xml""/><Default Extension=""xml"" ContentType=""application/xml""/><Override PartName=""/xl/workbook.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.sheet.main+xml""/><Override PartName=""/xl/worksheets/sheet1.xml"" ContentType=""application/vnd.openxmlformats-officedocument.spreadsheetml.worksheet+xml""/></Types>";

        private const string RootRels = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?><Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships""><Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/officeDocument"" Target=""xl/workbook.xml""/></Relationships>";

        private const string Workbook = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?><workbook xmlns=""http://schemas.openxmlformats.org/spreadsheetml/2006/main"" xmlns:r=""http://schemas.openxmlformats.org/officeDocument/2006/relationships""><sheets><sheet name=""Решение"" sheetId=""1"" r:id=""rId1""/></sheets></workbook>";

        private const string WorkbookRels = @"<?xml version=""1.0"" encoding=""UTF-8"" standalone=""yes""?><Relationships xmlns=""http://schemas.openxmlformats.org/package/2006/relationships""><Relationship Id=""rId1"" Type=""http://schemas.openxmlformats.org/officeDocument/2006/relationships/worksheet"" Target=""worksheets/sheet1.xml""/></Relationships>";

        private SortedDictionary<int, SortedDictionary<int, object>> rows =
            new SortedDictionary<int, SortedDictionary<int, object>>();

        public void Set(int row, int col, object value)
        {
            if (!rows.ContainsKey(row))
                rows[row] = new SortedDictionary<int, object>();
            rows[row][col] = value;
        }

        public void Save(string path)
        {
            using (FileStream fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                AddEntry(zip, "[Content_Types].xml", ContentTypes);
                AddEntry(zip, "_rels/.rels", RootRels);
                AddEntry(zip, "xl/workbook.xml", Workbook);
                AddEntry(zip, "xl/_rels/workbook.xml.rels", WorkbookRels);
                AddEntry(zip, "xl/worksheets/sheet1.xml", BuildSheet());
            }
        }

        private string BuildSheet()
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>");
            sb.Append("<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\">");
            sb.Append("<cols><col min=\"1\" max=\"1\" width=\"36\" customWidth=\"1\"/></cols>");
            sb.Append("<sheetData>");
            foreach (KeyValuePair<int, SortedDictionary<int, object>> r in rows)
            {
                sb.Append("<row r=\"" + r.Key + "\">");
                foreach (KeyValuePair<int, object> c in r.Value)
                {
                    string addr = ColLetter(c.Key) + r.Key;
                    if (c.Value is string)
                    {
                        sb.Append("<c r=\"" + addr + "\" t=\"inlineStr\"><is><t>" +
                                  Escape((string)c.Value) + "</t></is></c>");
                    }
                    else
                    {
                        sb.Append("<c r=\"" + addr + "\"><v>" +
                                  Convert.ToString(c.Value, System.Globalization.CultureInfo.InvariantCulture) +
                                  "</v></c>");
                    }
                }
                sb.Append("</row>");
            }
            sb.Append("</sheetData></worksheet>");
            return sb.ToString();
        }

        private static void AddEntry(ZipArchive zip, string name, string content)
        {
            ZipArchiveEntry entry = zip.CreateEntry(name);
            using (Stream st = entry.Open())
            using (StreamWriter w = new StreamWriter(st, new UTF8Encoding(false)))
            {
                w.Write(content);
            }
        }

        private static string ColLetter(int col)
        {
            string s = "";
            while (col > 0)
            {
                int rem = (col - 1) % 26;
                s = (char)('A' + rem) + s;
                col = (col - 1) / 26;
            }
            return s;
        }

        private static string Escape(string s)
        {
            return s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;");
        }
    }
}