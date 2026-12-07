using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Xml.Linq;

namespace TransportTask
{
    // Читает задачу из первого листа .xlsx без сторонних библиотек.
    // Ищет строку «Потребности»: числа справа от неё — потребности,
    // числа в строках над ней — стоимости и (последний столбец) запасы.
    public static class XlsxReader
    {
        private const int K = 100000; // ключ ячейки: строка * K + столбец

        public static bool ReadProblem(string path, out int[,] c, out int[] a, out int[] b)
        {
            c = null;
            a = null;
            b = null;
            Dictionary<long, string> cells = ReadFirstSheet(path);

            // строка с подписью «Потребности» (первая сверху)
            long labelKey = -1;
            foreach (long key in cells.Keys.OrderBy(k => k))
            {
                if (cells[key].Trim().ToLower().StartsWith("потребност"))
                {
                    labelKey = key;
                    break;
                }
            }
            if (labelKey < 0) return false;

            int labelRow = (int)(labelKey / K);
            int labelCol = (int)(labelKey % K);

            // потребности: числа правее подписи
            List<int> demand = new List<int>();
            int v;
            while (TryNum(cells, labelRow, labelCol + 1 + demand.Count, out v))
                demand.Add(v);
            int n = demand.Count;
            if (n == 0) return false;

            // строки над подписью: n стоимостей + запас, пока в строке одни числа
            List<int[]> rows = new List<int[]>();
            for (int r = labelRow - 1; r >= 1; r--)
            {
                int[] line = new int[n + 1];
                bool ok = true;
                for (int k = 0; k <= n && ok; k++)
                    ok = TryNum(cells, r, labelCol + 1 + k, out line[k]);
                if (!ok) break;
                rows.Insert(0, line);
            }
            if (rows.Count == 0) return false;

            int m = rows.Count;
            c = new int[m, n];
            a = new int[m];
            b = demand.ToArray();
            for (int i = 0; i < m; i++)
            {
                for (int j = 0; j < n; j++) c[i, j] = rows[i][j];
                a[i] = rows[i][n];
            }
            return true;
        }

        private static bool TryNum(Dictionary<long, string> cells, int row, int col, out int value)
        {
            value = 0;
            string s;
            double d;
            if (!cells.TryGetValue((long)row * K + col, out s)) return false;
            if (!double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out d)) return false;
            value = (int)Math.Round(d);
            return true;
        }

        private static Dictionary<long, string> ReadFirstSheet(string path)
        {
            Dictionary<long, string> cells = new Dictionary<long, string>();

            // FileShare.ReadWrite — чтобы читать файл, даже если он открыт в Excel
            using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
            using (ZipArchive zip = new ZipArchive(fs, ZipArchiveMode.Read))
            {
                // общие строки
                List<string> shared = new List<string>();
                ZipArchiveEntry ss = zip.GetEntry("xl/sharedStrings.xml");
                if (ss != null)
                {
                    foreach (XElement si in Load(ss).Root.Elements())
                        shared.Add(Text(si));
                }

                // путь к первому листу: workbook.xml -> rels
                XElement sheet = Load(zip.GetEntry("xl/workbook.xml")).Descendants()
                                     .First(e => e.Name.LocalName == "sheet");
                string rid = (string)sheet.Attributes().First(x => x.Name.LocalName == "id");
                string target = (string)Load(zip.GetEntry("xl/_rels/workbook.xml.rels")).Descendants()
                                     .First(e => e.Name.LocalName == "Relationship" && (string)e.Attribute("Id") == rid)
                                     .Attribute("Target");
                string sheetPath = target.StartsWith("/") ? target.TrimStart('/') : "xl/" + target;

                foreach (XElement cell in Load(zip.GetEntry(sheetPath)).Descendants()
                                              .Where(e => e.Name.LocalName == "c"))
                {
                    string type = (string)cell.Attribute("t");
                    string val;
                    if (type == "inlineStr")
                    {
                        val = Text(cell);
                    }
                    else
                    {
                        XElement ve = cell.Elements().FirstOrDefault(e => e.Name.LocalName == "v");
                        if (ve == null) continue;
                        val = ve.Value;
                        if (type == "s") val = shared[int.Parse(val)];
                    }

                    // адрес вида "C5" -> столбец 3, строка 5
                    string addr = (string)cell.Attribute("r");
                    int col = 0;
                    int p = 0;
                    while (p < addr.Length && char.IsLetter(addr[p]))
                    {
                        col = col * 26 + (char.ToUpper(addr[p]) - 'A' + 1);
                        p++;
                    }
                    int row = int.Parse(addr.Substring(p));
                    cells[(long)row * K + col] = val;
                }
            }
            return cells;
        }

        private static XDocument Load(ZipArchiveEntry entry)
        {
            using (Stream s = entry.Open())
                return XDocument.Load(s);
        }

        // весь текст внутри элемента (теги <t>)
        private static string Text(XElement e)
        {
            return string.Concat(e.Descendants().Where(d => d.Name.LocalName == "t").Select(t => t.Value));
        }
    }

}
