using ClosedXML.Excel;
using Microsoft.Win32;
using System.Globalization;
using System.IO;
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
using System.Xml.Serialization;

namespace TransportTask
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly List<TextBox> objectiveBoxes = new List<TextBox>();
        private readonly List<List<TextBox>> coefficientBoxes = new List<List<TextBox>>();
        private readonly List<ComboBox> signBoxes = new List<ComboBox>();
        private readonly List<TextBox> rightPartBoxes = new List<TextBox>();

        public MainWindow()
        {
            InitializeComponent();
            CreateInputTable(4, 3);
            LoadVariant21Data();
        }

        private void CreateTable_Click(object sender, RoutedEventArgs e)
        {
            int variables, constraints;
            if (!int.TryParse(VariableCountBox.Text, out variables) || !int.TryParse(ConstraintCountBox.Text, out constraints)
                || variables < 1 || variables > 20 || constraints < 1 || constraints > 20)
            {
                MessageBox.Show("Количество переменных и ограничений должно быть от 1 до 20.", "Проверка данных", MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            CreateInputTable(variables, constraints);
        }

        private void CreateInputTable(int variables, int constraints)
        {
            objectiveBoxes.Clear();
            coefficientBoxes.Clear();
            signBoxes.Clear();
            rightPartBoxes.Clear();
            ObjectivePanel.Children.Clear();
            ConstraintsGrid.Children.Clear();
            ConstraintsGrid.RowDefinitions.Clear();
            ConstraintsGrid.ColumnDefinitions.Clear();

            for (int j = 0; j < variables; j++)
            {
                StackPanel cell = new StackPanel { Margin = new Thickness(5) };
                cell.Children.Add(new TextBlock { Text = "x" + (j + 1), HorizontalAlignment = HorizontalAlignment.Center, FontWeight = FontWeights.Bold });
                TextBox box = new TextBox { Text = "0", Width = 75, HorizontalContentAlignment = HorizontalAlignment.Center };
                objectiveBoxes.Add(box);
                cell.Children.Add(box);
                ObjectivePanel.Children.Add(cell);
            }

            int columnCount = variables + 3;
            for (int c = 0; c < columnCount; c++)
                ConstraintsGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = c == 0 ? new GridLength(105) : (c <= variables ? new GridLength(85) : new GridLength(105)) });

            AddHeader("Ограничение", 0, 0);
            for (int j = 0; j < variables; j++) AddHeader("x" + (j + 1), j + 1, 0);
            AddHeader("Знак", variables + 1, 0);
            AddHeader("Правая часть", variables + 2, 0);

            for (int i = 0; i < constraints; i++)
            {
                ConstraintsGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                TextBlock rowTitle = new TextBlock { Text = "Ограничение " + (i + 1), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4) };
                Grid.SetRow(rowTitle, i + 1); Grid.SetColumn(rowTitle, 0); ConstraintsGrid.Children.Add(rowTitle);
                List<TextBox> rowBoxes = new List<TextBox>();
                for (int j = 0; j < variables; j++)
                {
                    TextBox box = new TextBox { Text = "0", HorizontalContentAlignment = HorizontalAlignment.Center, MinWidth = 65 };
                    rowBoxes.Add(box);
                    Grid.SetRow(box, i + 1); Grid.SetColumn(box, j + 1); ConstraintsGrid.Children.Add(box);
                }
                coefficientBoxes.Add(rowBoxes);
                ComboBox sign = new ComboBox { Margin = new Thickness(3), MinWidth = 85, SelectedIndex = 0 };
                sign.Items.Add("≤"); sign.Items.Add("≥"); sign.Items.Add("=");
                signBoxes.Add(sign);
                Grid.SetRow(sign, i + 1); Grid.SetColumn(sign, variables + 1); ConstraintsGrid.Children.Add(sign);
                TextBox right = new TextBox { Text = "0", HorizontalContentAlignment = HorizontalAlignment.Center };
                rightPartBoxes.Add(right);
                Grid.SetRow(right, i + 1); Grid.SetColumn(right, variables + 2); ConstraintsGrid.Children.Add(right);
            }
            ConstraintsGrid.RowDefinitions.Insert(0, new RowDefinition { Height = GridLength.Auto });
            ResultText.Text = "Таблица создана. Заполните коэффициенты задачи.";
            IterationsText.Text = "";
            DetailsText.Clear();
        }

        private void AddHeader(string text, int column, int row)
        {
            Border border = new Border { Background = new SolidColorBrush(Color.FromRgb(225, 233, 242)), Padding = new Thickness(5), Margin = new Thickness(2) };
            border.Child = new TextBlock { Text = text, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center };
            Grid.SetRow(border, row); Grid.SetColumn(border, column); ConstraintsGrid.Children.Add(border);
        }

        private LinearProgrammingTask ReadTask()
        {
            int n = objectiveBoxes.Count;
            double[] objective = objectiveBoxes.Select((b, i) => ParseNumber(b.Text, "Целевая функция, x" + (i + 1))).ToArray();
            List<LinearConstraint> constraints = new List<LinearConstraint>();
            for (int i = 0; i < coefficientBoxes.Count; i++)
            {
                double[] coefficients = coefficientBoxes[i].Select((b, j) => ParseNumber(b.Text, "Ограничение " + (i + 1) + ", x" + (j + 1))).ToArray();
                double right = ParseNumber(rightPartBoxes[i].Text, "Правая часть ограничения " + (i + 1));
                constraints.Add(new LinearConstraint
                {
                    Coefficients = coefficients,
                    RightPart = right,
                    Sign = (ConstraintSign)signBoxes[i].SelectedIndex
                });
            }
            return new LinearProgrammingTask
            {
                IsMaximization = ObjectiveTypeBox.SelectedIndex == 0,
                Objective = objective,
                Constraints = constraints.ToArray()
            };
        }

        private double ParseNumber(string text, string field)
        {
            double value;
            string normalized = (text ?? "").Trim().Replace(',', '.');
            if (!double.TryParse(normalized, NumberStyles.Float, CultureInfo.InvariantCulture, out value) || double.IsNaN(value) || double.IsInfinity(value))
                throw new ArgumentException("Проверьте поле «" + field + "». Введите число.");
            return value;
        }

        private void Solve_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LinearProgrammingTask task = ReadTask();
                SimplexResult result = new SimplexSolver().Solve(task);
                if (!result.Success)
                {
                    ResultText.Text = result.Message;
                    ResultText.Foreground = Brushes.DarkRed;
                }
                else
                {
                    StringBuilder answer = new StringBuilder();
                    answer.AppendLine("Оптимальное решение найдено:");
                    for (int i = 0; i < result.Variables.Length; i++)
                        answer.AppendLine("x" + (i + 1) + " = " + result.Variables[i].ToString("0.####", CultureInfo.CurrentCulture));
                    answer.Append("Максимальное/минимальное значение F = ").Append(result.ObjectiveValue.ToString("0.####", CultureInfo.CurrentCulture));
                    ResultText.Text = answer.ToString();
                    ResultText.Foreground = Brushes.DarkGreen;
                }
                IterationsText.Text = "Количество итераций: " + result.Iterations;
                DetailsText.Text = result.Details;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, "Ошибка ввода или решения", MessageBoxButton.OK, MessageBoxImage.Warning);
            }
        }

        private void Clear_Click(object sender, RoutedEventArgs e)
        {
            foreach (TextBox box in objectiveBoxes) box.Text = "0";
            foreach (List<TextBox> row in coefficientBoxes) foreach (TextBox box in row) box.Text = "0";
            foreach (ComboBox sign in signBoxes) sign.SelectedIndex = 0;
            foreach (TextBox box in rightPartBoxes) box.Text = "0";
            ResultText.Text = "Поля очищены. Введите новую задачу.";
            ResultText.Foreground = Brushes.Black;
            IterationsText.Text = "";
            DetailsText.Clear();
        }

        private void LoadVariant21_Click(object sender, RoutedEventArgs e)
        {
            VariableCountBox.Text = "4";
            ConstraintCountBox.Text = "3";
            CreateInputTable(4, 3);
            LoadVariant21Data();
        }

        private void LoadVariant21Data()
        {
            double[] objective = { 60, 70, 120, 130 };
            double[,] matrix = { { 1, 1, 1, 1 }, { 6, 5, 4, 3 }, { 4, 6, 10, 13 } };
            double[] right = { 16, 110, 100 };
            for (int j = 0; j < 4; j++) objectiveBoxes[j].Text = objective[j].ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < 3; i++)
            {
                for (int j = 0; j < 4; j++) coefficientBoxes[i][j].Text = matrix[i, j].ToString(CultureInfo.InvariantCulture);
                signBoxes[i].SelectedIndex = 0;
                rightPartBoxes[i].Text = right[i].ToString(CultureInfo.InvariantCulture);
            }
            ObjectiveTypeBox.SelectedIndex = 0;
            ResultText.Text = "Загружены исходные данные варианта 21. Нажмите «Решить».";
            ResultText.Foreground = Brushes.Black;
            DetailsText.Clear();
        }

        private void Save_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                LinearProgrammingTask task = ReadTask();
                SaveFileDialog dialog = new SaveFileDialog { Filter = "Файл задачи XML (*.xml)|*.xml", DefaultExt = ".xml", FileName = "Задача.xml" };
                if (dialog.ShowDialog() == true)
                {
                    XmlSerializer serializer = new XmlSerializer(typeof(LinearProgrammingTask));
                    using (FileStream stream = new FileStream(dialog.FileName, FileMode.Create)) serializer.Serialize(stream, task);
                    MessageBox.Show("Задача сохранена.", "Сохранение", MessageBoxButton.OK, MessageBoxImage.Information);
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Ошибка сохранения", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }

        private void Open_Click(object sender, RoutedEventArgs e)
        {
            OpenFileDialog dialog = new OpenFileDialog { Filter = "Файл задачи XML (*.xml)|*.xml" };
            if (dialog.ShowDialog() != true) return;
            try
            {
                LinearProgrammingTask task;
                XmlSerializer serializer = new XmlSerializer(typeof(LinearProgrammingTask));
                using (FileStream stream = new FileStream(dialog.FileName, FileMode.Open)) task = (LinearProgrammingTask)serializer.Deserialize(stream);
                if (task.Objective == null || task.Objective.Length < 1 || task.Objective.Length > 20 || task.Constraints == null || task.Constraints.Length < 1 || task.Constraints.Length > 20)
                    throw new InvalidDataException("Файл содержит недопустимые размеры задачи.");
                if (task.Constraints.Any(c => c.Coefficients == null || c.Coefficients.Length != task.Objective.Length))
                    throw new InvalidDataException("В файле нарушено соответствие количества коэффициентов.");
                VariableCountBox.Text = task.Objective.Length.ToString();
                ConstraintCountBox.Text = task.Constraints.Length.ToString();
                CreateInputTable(task.Objective.Length, task.Constraints.Length);
                ObjectiveTypeBox.SelectedIndex = task.IsMaximization ? 0 : 1;
                for (int j = 0; j < task.Objective.Length; j++) objectiveBoxes[j].Text = task.Objective[j].ToString(CultureInfo.InvariantCulture);
                for (int i = 0; i < task.Constraints.Length; i++)
                {
                    for (int j = 0; j < task.Objective.Length; j++) coefficientBoxes[i][j].Text = task.Constraints[i].Coefficients[j].ToString(CultureInfo.InvariantCulture);
                    signBoxes[i].SelectedIndex = (int)task.Constraints[i].Sign;
                    rightPartBoxes[i].Text = task.Constraints[i].RightPart.ToString(CultureInfo.InvariantCulture);
                }
                ResultText.Text = "Задача загружена из файла.";
                DetailsText.Clear();
            }
            catch (Exception ex) { MessageBox.Show("Не удалось загрузить задачу: " + ex.Message, "Ошибка загрузки", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }
}