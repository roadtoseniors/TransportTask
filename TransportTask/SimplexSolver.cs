using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace TransportTask
{
    public class SimplexResult
    {
        public bool Success { get; set; }
        public string Message { get; set; }
        public double[] Variables { get; set; }
        public double ObjectiveValue { get; set; }
        public int Iterations { get; set; }
        public string Details { get; set; }
    }

    /// <summary>
    /// Двухфазный симплекс-метод для задач с x >= 0 и ограничениями <=, >=, =.
    /// </summary>
    public class SimplexSolver
    {
        private const double Eps = 1e-9;
        private const int MaxIterations = 10000;

        private class RowInfo
        {
            public double[] Values;
            public double Right;
            public ConstraintSign Sign;
        }

        public SimplexResult Solve(LinearProgrammingTask task)
        {
            if (task == null || task.Objective == null || task.Objective.Length == 0)
                throw new ArgumentException("Не заданы переменные целевой функции.");
            if (task.Constraints == null || task.Constraints.Length == 0)
                throw new ArgumentException("Добавьте хотя бы одно ограничение.");

            int originalCount = task.Objective.Length;
            List<RowInfo> rows = new List<RowInfo>();
            foreach (LinearConstraint constraint in task.Constraints)
            {
                if (constraint.Coefficients == null || constraint.Coefficients.Length != originalCount)
                    throw new ArgumentException("Количество коэффициентов в ограничении не совпадает с количеством переменных.");
                if (double.IsNaN(constraint.RightPart) || double.IsInfinity(constraint.RightPart))
                    throw new ArgumentException("Некорректная правая часть ограничения.");
                for (int j = 0; j < originalCount; j++)
                    if (double.IsNaN(constraint.Coefficients[j]) || double.IsInfinity(constraint.Coefficients[j]))
                        throw new ArgumentException("Коэффициенты должны быть конечными числами.");

                RowInfo row = new RowInfo
                {
                    Values = (double[])constraint.Coefficients.Clone(),
                    Right = constraint.RightPart,
                    Sign = constraint.Sign
                };
                if (row.Right < -Eps)
                {
                    row.Right = -row.Right;
                    for (int j = 0; j < row.Values.Length; j++) row.Values[j] = -row.Values[j];
                    if (row.Sign == ConstraintSign.LessOrEqual) row.Sign = ConstraintSign.GreaterOrEqual;
                    else if (row.Sign == ConstraintSign.GreaterOrEqual) row.Sign = ConstraintSign.LessOrEqual;
                }
                rows.Add(row);
            }

            int slackCount = rows.Count(r => r.Sign != ConstraintSign.Equal);
            int artificialCount = rows.Count(r => r.Sign != ConstraintSign.LessOrEqual);
            int totalCount = originalCount + slackCount + artificialCount;
            int[] basis = new int[rows.Count];
            bool[] artificial = new bool[totalCount];
            double[,] table = new double[rows.Count + 1, totalCount + 1];
            int slackIndex = originalCount;
            int artificialIndex = originalCount + slackCount;

            for (int i = 0; i < rows.Count; i++)
            {
                for (int j = 0; j < originalCount; j++) table[i + 1, j] = rows[i].Values[j];
                table[i + 1, totalCount] = rows[i].Right;
                if (rows[i].Sign == ConstraintSign.LessOrEqual)
                {
                    table[i + 1, slackIndex] = 1;
                    basis[i] = slackIndex++;
                }
                else if (rows[i].Sign == ConstraintSign.GreaterOrEqual)
                {
                    table[i + 1, slackIndex++] = -1;
                    table[i + 1, artificialIndex] = 1;
                    basis[i] = artificialIndex;
                    artificial[artificialIndex++] = true;
                }
                else
                {
                    table[i + 1, artificialIndex] = 1;
                    basis[i] = artificialIndex;
                    artificial[artificialIndex++] = true;
                }
            }

            StringBuilder log = new StringBuilder();
            int iterations = 0;

            if (artificialCount > 0)
            {
                double[] phaseOneCosts = new double[totalCount];
                for (int j = 0; j < totalCount; j++) if (artificial[j]) phaseOneCosts[j] = -1;
                SetObjective(table, basis, phaseOneCosts, rows.Count, totalCount);
                log.AppendLine("ФАЗА I. Поиск допустимого базисного решения.");
                AppendTable(log, table, basis, totalCount);
                if (!RunSimplex(table, basis, rows.Count, totalCount, ref iterations, log))
                    return Failure("Не удалось завершить первую фазу симплекс-метода.", iterations, log);
                if (table[0, totalCount] < -1e-7)
                    return Failure("Задача не имеет допустимого решения (ограничения несовместны).", iterations, log);

                // Удаляем искусственные базисные переменные; нулевые избыточные строки исключаем.
                List<int> keepRows = new List<int>();
                for (int i = 0; i < rows.Count; i++)
                {
                    if (artificial[basis[i]])
                    {
                        int entering = -1;
                        for (int j = 0; j < totalCount; j++)
                            if (!artificial[j] && Math.Abs(table[i + 1, j]) > Eps) { entering = j; break; }
                        if (entering >= 0) Pivot(table, basis, i + 1, entering, totalCount);
                        else if (Math.Abs(table[i + 1, totalCount]) <= 1e-7)
                            continue;
                        else
                            return Failure("Задача не имеет допустимого решения.", iterations, log);
                    }
                    keepRows.Add(i);
                }

                if (keepRows.Count != rows.Count)
                {
                    double[,] reduced = new double[keepRows.Count + 1, totalCount + 1];
                    int[] newBasis = new int[keepRows.Count];
                    for (int i = 0; i < keepRows.Count; i++)
                    {
                        int old = keepRows[i];
                        newBasis[i] = basis[old];
                        for (int j = 0; j <= totalCount; j++) reduced[i + 1, j] = table[old + 1, j];
                    }
                    table = reduced;
                    basis = newBasis;
                    rows = keepRows.Select(i => rows[i]).ToList();
                }
            }

            // Искусственные столбцы удаляются. Остаются исходные и добавочные переменные.
            int phaseTwoCount = originalCount + slackCount;
            double[,] phaseTwo = new double[rows.Count + 1, phaseTwoCount + 1];
            int[] phaseTwoBasis = new int[rows.Count];
            for (int i = 0; i < rows.Count; i++)
            {
                phaseTwoBasis[i] = basis[i];
                for (int j = 0; j < phaseTwoCount; j++) phaseTwo[i + 1, j] = table[i + 1, j];
                phaseTwo[i + 1, phaseTwoCount] = table[i + 1, totalCount];
            }

            double[] costs = new double[phaseTwoCount];
            for (int j = 0; j < originalCount; j++)
                costs[j] = task.IsMaximization ? task.Objective[j] : -task.Objective[j];
            SetObjective(phaseTwo, phaseTwoBasis, costs, rows.Count, phaseTwoCount);
            log.AppendLine("ФАЗА II. Оптимизация целевой функции.");
            AppendTable(log, phaseTwo, phaseTwoBasis, phaseTwoCount);
            if (!RunSimplex(phaseTwo, phaseTwoBasis, rows.Count, phaseTwoCount, ref iterations, log))
                return Failure("Целевая функция не ограничена: конечного оптимума нет.", iterations, log);

            double[] solution = new double[originalCount];
            for (int i = 0; i < rows.Count; i++)
                if (phaseTwoBasis[i] < originalCount) solution[phaseTwoBasis[i]] = Clean(phaseTwo[i + 1, phaseTwoCount]);
            double objective = 0;
            for (int j = 0; j < originalCount; j++) objective += task.Objective[j] * solution[j];

            log.AppendLine("Оптимальная симплекс-таблица:");
            AppendTable(log, phaseTwo, phaseTwoBasis, phaseTwoCount);
            return new SimplexResult
            {
                Success = true,
                Message = "Оптимальное решение найдено.",
                Variables = solution,
                ObjectiveValue = objective,
                Iterations = iterations,
                Details = log.ToString()
            };
        }

        private static bool RunSimplex(double[,] t, int[] basis, int m, int n, ref int iterations, StringBuilder log)
        {
            while (iterations < MaxIterations)
            {
                int entering = -1;
                // Правило Бланда: первый отрицательный коэффициент исключает многие случаи зацикливания.
                for (int j = 0; j < n; j++)
                    if (t[0, j] < -Eps) { entering = j; break; }
                if (entering < 0) return true;

                int leaving = -1;
                double bestRatio = double.PositiveInfinity;
                for (int i = 1; i <= m; i++)
                {
                    double a = t[i, entering];
                    if (a > Eps)
                    {
                        double ratio = t[i, n] / a;
                        if (ratio < bestRatio - Eps || (Math.Abs(ratio - bestRatio) <= Eps && (leaving < 0 || basis[i - 1] < basis[leaving - 1])))
                        {
                            bestRatio = ratio;
                            leaving = i;
                        }
                    }
                }
                if (leaving < 0) return false;
                int oldBasis = basis[leaving - 1];
                Pivot(t, basis, leaving, entering, n);
                iterations++;
                log.AppendLine("Итерация " + iterations + ": в базис входит x" + (entering + 1) + ", выходит переменная с индексом " + (oldBasis + 1) + ".");
                AppendTable(log, t, basis, n);
            }
            throw new InvalidOperationException("Превышено максимальное количество итераций. Возможно, задача вырождена или имеет циклический процесс.");
        }

        private static void SetObjective(double[,] t, int[] basis, double[] costs, int m, int n)
        {
            for (int j = 0; j < n; j++) t[0, j] = -costs[j];
            t[0, n] = 0;
            for (int i = 0; i < m; i++)
            {
                double cb = costs[basis[i]];
                if (Math.Abs(cb) > Eps)
                    for (int j = 0; j <= n; j++) t[0, j] += cb * t[i + 1, j];
            }
        }

        private static void Pivot(double[,] t, int[] basis, int pivotRow, int pivotColumn, int n)
        {
            int m = t.GetLength(0) - 1;
            double pivot = t[pivotRow, pivotColumn];
            for (int j = 0; j <= n; j++) t[pivotRow, j] /= pivot;
            for (int i = 0; i <= m; i++)
            {
                if (i == pivotRow) continue;
                double factor = t[i, pivotColumn];
                if (Math.Abs(factor) <= Eps) continue;
                for (int j = 0; j <= n; j++) t[i, j] -= factor * t[pivotRow, j];
            }
            basis[pivotRow - 1] = pivotColumn;
        }

        private static void AppendTable(StringBuilder log, double[,] t, int[] basis, int n)
        {
            log.Append("Базис\t");
            for (int j = 0; j < n; j++) log.Append("x" + (j + 1) + "\t");
            log.AppendLine("Свободный член");
            for (int i = 0; i < basis.Length; i++)
            {
                log.Append("x" + (basis[i] + 1) + "\t");
                for (int j = 0; j < n; j++) log.Append(Format(t[i + 1, j]) + "\t");
                log.AppendLine(Format(t[i + 1, n]));
            }
            log.Append("F\t");
            for (int j = 0; j < n; j++) log.Append(Format(t[0, j]) + "\t");
            log.AppendLine(Format(t[0, n]));
            log.AppendLine();
        }

        private static string Format(double value) { return Clean(value).ToString("0.####", System.Globalization.CultureInfo.InvariantCulture); }
        private static double Clean(double value) { return Math.Abs(value) < 1e-8 ? 0 : value; }
        private static SimplexResult Failure(string message, int iterations, StringBuilder log)
        {
            return new SimplexResult { Success = false, Message = message, Iterations = iterations, Details = log.ToString() };
        }
    }

}
