using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using System.IO;
using ClosedXML.Excel;
using Microsoft.Win32;

namespace TransportTask
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private TextBox[,] costBoxes;
        private TextBox[] supplyBoxes;
        private TextBox[] demandBoxes;
        private int curM;
        private int curN;

        // результаты последнего решения (для выгрузки в Excel)
        private Problem lastProblem;
        private string lastMethod;
        private int[,] lastInitial;
        private bool[,] lastInitialBasis;
        private int[,] lastOptimal;
        private bool[,] lastOptimalBasis;
        private int[] lastU;
        private int[] lastV;

        public MainWindow()
        {
            InitializeComponent();
            BuildTable(3, 5);
        }

        // ---------- построение таблицы ввода ----------

        private void BuildTable(int m, int n)
        {
            curM = m;
            curN = n;
            InputGrid.Children.Clear();
            InputGrid.RowDefinitions.Clear();
            InputGrid.ColumnDefinitions.Clear();

            for (int j = 0; j < n + 2; j++)
                InputGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int i = 0; i < m + 2; i++)
                InputGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            costBoxes = new TextBox[m, n];
            supplyBoxes = new TextBox[m];
            demandBoxes = new TextBox[n];

            for (int j = 0; j < n; j++)
                AddLabel("B" + (j + 1), 0, j + 1);
            AddLabel("Запасы", 0, n + 1);

            for (int i = 0; i < m; i++)
            {
                AddLabel("A" + (i + 1), i + 1, 0);
                for (int j = 0; j < n; j++)
                {
                    costBoxes[i, j] = AddBox(i + 1, j + 1);
                }
                supplyBoxes[i] = AddBox(i + 1, n + 1);
            }

            AddLabel("Потребности", m + 1, 0);
            for (int j = 0; j < n; j++)
                demandBoxes[j] = AddBox(m + 1, j + 1);
        }

        private void AddLabel(string text, int row, int col)
        {
            TextBlock tb = new TextBlock();
            tb.Text = text;
            tb.Margin = new Thickness(4);
            tb.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetRow(tb, row);
            Grid.SetColumn(tb, col);
            InputGrid.Children.Add(tb);
        }

        private TextBox AddBox(int row, int col)
        {
            TextBox tb = new TextBox();
            tb.Width = 60;
            tb.Margin = new Thickness(2);
            tb.Text = "";
            Grid.SetRow(tb, row);
            Grid.SetColumn(tb, col);
            InputGrid.Children.Add(tb);
            return tb;
        }

        // ---------- кнопки ----------

        private void Create_Click(object sender, RoutedEventArgs e)
        {
            int m, n;
            if (!int.TryParse(TbM.Text, out m) || !int.TryParse(TbN.Text, out n) ||
                m < 1 || n < 1 || m > 15 || n > 15)
            {
                MessageBox.Show("Введите количество поставщиков и потребителей (от 1 до 15).");
                return;
            }
            BuildTable(m, n);
        }

        private void LoadExcel_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dlg = new OpenFileDialog();
            dlg.Filter = "Excel (*.xlsx)|*.xlsx";
            if (dlg.ShowDialog() != true) return;

            try
            {
                int[,] c;
                int[] a;
                int[] b;
                if (!XlsxReader.ReadProblem(dlg.FileName, out c, out a, out b))
                {
                    MessageBox.Show("В файле не найдена таблица: нужна строка «Потребности» с числами и строки стоимостей над ней.");
                    return;
                }

                TbM.Text = a.Length.ToString();
                TbN.Text = b.Length.ToString();
                BuildTable(a.Length, b.Length);
                for (int i = 0; i < a.Length; i++)
                {
                    supplyBoxes[i].Text = a[i].ToString();
                    for (int j = 0; j < b.Length; j++)
                        costBoxes[i, j].Text = c[i, j].ToString();
                }
                for (int j = 0; j < b.Length; j++)
                    demandBoxes[j].Text = b[j].ToString();

                TbOutput.Clear();
                lastProblem = null;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось прочитать файл: " + ex.Message);
            }
        }

        private bool ReadInput(out int[,] c, out int[] a, out int[] b)
        {
            c = new int[curM, curN];
            a = new int[curM];
            b = new int[curN];

            for (int i = 0; i < curM; i++)
            {
                if (!ParseCell(supplyBoxes[i], out a[i])) return false;
                for (int j = 0; j < curN; j++)
                    if (!ParseCell(costBoxes[i, j], out c[i, j])) return false;
            }
            for (int j = 0; j < curN; j++)
                if (!ParseCell(demandBoxes[j], out b[j])) return false;
            return true;
        }

        private bool ParseCell(TextBox tb, out int value)
        {
            if (tb.Text.Trim() == "")
            {
                value = 0;
                return true;
            }
            if (!int.TryParse(tb.Text.Trim(), out value) || value < 0)
            {
                MessageBox.Show("Все значения должны быть целыми неотрицательными числами.");
                tb.Focus();
                return false;
            }
            return true;
        }

        private void Solve_Click(object sender, RoutedEventArgs e)
        {
            int[,] c;
            int[] a;
            int[] b;
            if (!ReadInput(out c, out a, out b)) return;

            StringBuilder sb = new StringBuilder();

            // 1. проверка баланса
            int sumA = Solver.Sum(a);
            int sumB = Solver.Sum(b);
            sb.AppendLine("Сумма запасов = " + sumA + ", сумма потребностей = " + sumB);

            Problem p = Solver.Balance(c, a, b);

            if (sumA == sumB)
            {
                sb.AppendLine("Задача сбалансирована (закрытая).");
            }
            else if (sumA > sumB)
            {
                sb.AppendLine("Задача НЕ сбалансирована: запасы больше потребностей.");
                sb.AppendLine("Добавлен фиктивный потребитель (столбец) с потребностью " + (sumA - sumB) + ", стоимости = 0.");
            }
            else
            {
                sb.AppendLine("Задача НЕ сбалансирована: потребности больше запасов.");
                sb.AppendLine("Добавлен фиктивный поставщик (строка) с запасом " + (sumB - sumA) + ", стоимости = 0.");
            }

            sb.AppendLine();
            sb.AppendLine("Таблица стоимостей:");
            sb.Append(Solver.CostTable(p));
            sb.AppendLine();

            // 2. начальный план выбранным методом
            int[,] x;
            bool[,] basis;
            if (CbMethod.SelectedIndex == 0)
            {
                sb.AppendLine("=== Метод северо-западного угла ===");
                x = Solver.NorthWest(p, out basis);
            }
            else
            {
                sb.AppendLine("=== Метод минимального элемента ===");
                x = Solver.MinElement(p, out basis);
            }
            sb.Append(Solver.PlanTable(p, x, basis));
            sb.AppendLine("Стоимость перевозок: " + Solver.TotalCost(p, x));

            // запоминаем начальный план (Optimize меняет x и basis на месте)
            lastProblem = p;
            lastMethod = CbMethod.SelectedIndex == 0 ? "Метод северо-западного угла" : "Метод минимального элемента";
            lastInitial = (int[,])x.Clone();
            lastInitialBasis = (bool[,])basis.Clone();
            sb.AppendLine();

            // 3. метод потенциалов (шаги не выводим, только готовая таблица)
            sb.AppendLine("=== Метод потенциалов ===");
            int[] u;
            int[] v;
            int[,] opt = Solver.Optimize(p, x, basis, new StringBuilder(), out u, out v);
            sb.Append(Solver.PlanTable(p, opt, basis));
            sb.AppendLine("Минимальная стоимость перевозок: " + Solver.TotalCost(p, opt));

            lastOptimal = opt;
            lastOptimalBasis = basis;
            lastU = u;
            lastV = v;

            TbOutput.Text = sb.ToString();
        }

        // ---------- очистить ----------

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            for (int i = 0; i < curM; i++)
            {
                supplyBoxes[i].Text = "";
                for (int j = 0; j < curN; j++)
                    costBoxes[i, j].Text = "";
            }
            for (int j = 0; j < curN; j++)
                demandBoxes[j].Text = "";

            TbOutput.Clear();
            lastProblem = null;
        }

        // ---------- выгрузка в Excel ----------

        private void Export_Click(object sender, RoutedEventArgs e)
        {
            if (lastProblem == null)
            {
                MessageBox.Show("Сначала нажмите «Решить».");
                return;
            }

            SaveFileDialog dlg = new SaveFileDialog();
            dlg.Filter = "Excel (*.xlsx)|*.xlsx";
            dlg.FileName = "Решение.xlsx";
            if (dlg.ShowDialog() != true) return;

            try
            {
                XlsxWriter xw = new XlsxWriter();
                Problem p = lastProblem;
                int row = 1;

                xw.Set(row, 1, "Исходная задача (после балансировки)");
                row = WriteTable(xw, row + 1, p, null, null);

                xw.Set(row, 1, lastMethod);
                row = WriteTable(xw, row + 1, p, lastInitial, lastInitialBasis);
                xw.Set(row - 1, 1, "Стоимость перевозок");
                xw.Set(row - 1, 2, Solver.TotalCost(p, lastInitial));
                row++;

                xw.Set(row, 1, "Метод потенциалов");
                row = WriteTable(xw, row + 1, p, lastOptimal, lastOptimalBasis);
                xw.Set(row - 1, 1, "Минимальная стоимость перевозок");
                xw.Set(row - 1, 2, Solver.TotalCost(p, lastOptimal));

                xw.Save(dlg.FileName);
                MessageBox.Show("Файл сохранён.");
            }
            catch (Exception ex)
            {
                MessageBox.Show("Не удалось сохранить файл: " + ex.Message);
            }
        }

        // Пишет таблицу. Если x == null — пишет стоимости, иначе план перевозок.
        // Возвращает номер строки после таблицы (+ пустая строка).
        private int WriteTable(XlsxWriter xw, int row, Problem p, int[,] x, bool[,] basis)
        {
            for (int j = 0; j < p.N; j++)
                xw.Set(row, j + 2, Solver.ColName(p, j));
            xw.Set(row, p.N + 2, "Запасы");

            for (int i = 0; i < p.M; i++)
            {
                xw.Set(row + 1 + i, 1, Solver.RowName(p, i));
                for (int j = 0; j < p.N; j++)
                {
                    if (x == null)
                        xw.Set(row + 1 + i, j + 2, p.C[i, j]);
                    else if (x[i, j] != 0 || basis[i, j])
                        xw.Set(row + 1 + i, j + 2, x[i, j]);
                }
                xw.Set(row + 1 + i, p.N + 2, p.A[i]);
            }

            xw.Set(row + p.M + 1, 1, "Потребности");
            for (int j = 0; j < p.N; j++)
                xw.Set(row + p.M + 1, j + 2, p.B[j]);

            return row + p.M + 3;
        }
    }
}