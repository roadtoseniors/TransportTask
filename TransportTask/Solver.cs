using System;
using System.Collections.Generic;
using System.Text;

namespace TransportTask
{
    public class Problem
    {
        public int[,] C;      // стоимости
        public int[] A;       // запасы
        public int[] B;       // потребности
        public bool FakeRow;  // добавлен фиктивный поставщик
        public bool FakeCol;  // добавлен фиктивный потребитель

        public int M { get { return A.Length; } }
        public int N { get { return B.Length; } }
    }

    public static class Solver
    {
        public static int Sum(int[] arr)
        {
            int s = 0;
            for (int i = 0; i < arr.Length; i++) s += arr[i];
            return s;
        }

        // ---------- балансировка ----------

        public static Problem Balance(int[,] c, int[] a, int[] b)
        {
            int m = a.Length;
            int n = b.Length;
            int sumA = Sum(a);
            int sumB = Sum(b);

            Problem p = new Problem();

            if (sumA > sumB)
            {
                // нужен фиктивный потребитель (новый столбец)
                p.C = new int[m, n + 1];
                p.A = (int[])a.Clone();
                p.B = new int[n + 1];
                for (int j = 0; j < n; j++) p.B[j] = b[j];
                p.B[n] = sumA - sumB;
                for (int i = 0; i < m; i++)
                    for (int j = 0; j < n; j++)
                        p.C[i, j] = c[i, j];
                p.FakeCol = true;
            }
            else if (sumB > sumA)
            {
                // нужен фиктивный поставщик (новая строка)
                p.C = new int[m + 1, n];
                p.A = new int[m + 1];
                p.B = (int[])b.Clone();
                for (int i = 0; i < m; i++) p.A[i] = a[i];
                p.A[m] = sumB - sumA;
                for (int i = 0; i < m; i++)
                    for (int j = 0; j < n; j++)
                        p.C[i, j] = c[i, j];
                p.FakeRow = true;
            }
            else
            {
                p.C = (int[,])c.Clone();
                p.A = (int[])a.Clone();
                p.B = (int[])b.Clone();
            }
            return p;
        }

        // ---------- метод северо-западного угла ----------

        public static int[,] NorthWest(Problem p, out bool[,] basis)
        {
            int m = p.M;
            int n = p.N;
            int[] a = (int[])p.A.Clone();
            int[] b = (int[])p.B.Clone();
            int[,] x = new int[m, n];
            basis = new bool[m, n];

            int i = 0;
            int j = 0;
            while (true)
            {
                int q = Math.Min(a[i], b[j]);
                x[i, j] = q;
                basis[i, j] = true;
                a[i] -= q;
                b[j] -= q;

                if (i == m - 1 && j == n - 1) break;

                if (a[i] == 0 && b[j] == 0)
                {
                    // вырожденный случай: вычёркиваем только одну линию,
                    // в следующей клетке будет базисный ноль
                    if (i < m - 1) i++;
                    else j++;
                }
                else if (a[i] == 0) i++;
                else j++;
            }
            return x;
        }

        // ---------- метод минимального элемента ----------

        public static int[,] MinElement(Problem p, out bool[,] basis)
        {
            int m = p.M;
            int n = p.N;
            int[] a = (int[])p.A.Clone();
            int[] b = (int[])p.B.Clone();
            int[,] x = new int[m, n];
            basis = new bool[m, n];
            bool[] rowDone = new bool[m];
            bool[] colDone = new bool[n];
            int rowsLeft = m;
            int colsLeft = n;

            while (rowsLeft > 0 && colsLeft > 0)
            {
                int bi = -1;
                int bj = -1;
                for (int i = 0; i < m; i++)
                {
                    if (rowDone[i]) continue;
                    for (int j = 0; j < n; j++)
                    {
                        if (colDone[j]) continue;
                        if (bi < 0 || p.C[i, j] < p.C[bi, bj])
                        {
                            bi = i;
                            bj = j;
                        }
                    }
                }

                int q = Math.Min(a[bi], b[bj]);
                x[bi, bj] = q;
                basis[bi, bj] = true;
                a[bi] -= q;
                b[bj] -= q;

                if (a[bi] == 0 && b[bj] == 0)
                {
                    if (rowsLeft == 1 && colsLeft == 1)
                    {
                        rowDone[bi] = true; rowsLeft--;
                        colDone[bj] = true; colsLeft--;
                    }
                    else if (rowsLeft > 1)
                    {
                        rowDone[bi] = true; rowsLeft--;
                    }
                    else
                    {
                        colDone[bj] = true; colsLeft--;
                    }
                }
                else if (a[bi] == 0)
                {
                    rowDone[bi] = true; rowsLeft--;
                }
                else
                {
                    colDone[bj] = true; colsLeft--;
                }
            }
            return x;
        }

        // ---------- метод потенциалов ----------

        public static int[,] Optimize(Problem p, int[,] x, bool[,] basis, StringBuilder log,
                                      out int[] u, out int[] v)
        {
            int m = p.M;
            int n = p.N;
            u = new int[m];
            v = new int[n];
            int iter = 0;

            while (iter < 1000)
            {
                // 1. потенциалы: u[i] + v[j] = c[i,j] для базисных клеток, u[0] = 0
                bool[] uSet = new bool[m];
                bool[] vSet = new bool[n];
                Array.Clear(u, 0, m);
                Array.Clear(v, 0, n);
                uSet[0] = true;
                bool changed = true;
                while (changed)
                {
                    changed = false;
                    for (int i = 0; i < m; i++)
                    {
                        for (int j = 0; j < n; j++)
                        {
                            if (!basis[i, j]) continue;
                            if (uSet[i] && !vSet[j])
                            {
                                v[j] = p.C[i, j] - u[i];
                                vSet[j] = true;
                                changed = true;
                            }
                            else if (!uSet[i] && vSet[j])
                            {
                                u[i] = p.C[i, j] - v[j];
                                uSet[i] = true;
                                changed = true;
                            }
                        }
                    }
                }

                // 2. оценки свободных клеток: d = c - u - v, ищем самую отрицательную
                int si = -1;
                int sj = -1;
                int minD = 0;
                for (int i = 0; i < m; i++)
                {
                    for (int j = 0; j < n; j++)
                    {
                        if (basis[i, j]) continue;
                        int d = p.C[i, j] - u[i] - v[j];
                        if (d < minD)
                        {
                            minD = d;
                            si = i;
                            sj = j;
                        }
                    }
                }

                log.AppendLine("--- Итерация " + (iter + 1) + " ---");
                log.AppendLine("План и потенциалы (u справа, v снизу):");
                log.Append(PotentialTable(p, x, basis, u, v));
                log.AppendLine();
                log.AppendLine("Оценки свободных клеток (c - u - v):");
                log.Append(DeltaTable(p, basis, u, v, si, sj));

                if (si < 0)
                {
                    log.AppendLine();
                    log.AppendLine("Все оценки >= 0, план оптимален.");
                    return x;
                }

                log.AppendLine();
                log.AppendLine("Минимальная оценка " + minD + " в клетке " + RowName(p, si) + "-" + ColName(p, sj) +
                               " (отмечена *), вводим её в базис.");

                // 3. цикл пересчёта
                List<int[]> path = new List<int[]>();
                path.Add(new int[] { si, sj });
                if (!FindCycle(basis, m, n, si, sj, path, true))
                {
                    log.AppendLine("Не удалось построить цикл.");
                    return x;
                }

                int theta = int.MaxValue;
                int leave = -1;
                for (int k = 1; k < path.Count; k += 2)
                {
                    int val = x[path[k][0], path[k][1]];
                    if (val < theta)
                    {
                        theta = val;
                        leave = k;
                    }
                }

                log.AppendLine("Цикл пересчёта (+ / - у клеток), theta = " + theta + ":");
                log.Append(CycleTable(p, x, basis, path));

                for (int k = 0; k < path.Count; k++)
                {
                    if (k % 2 == 0) x[path[k][0], path[k][1]] += theta;
                    else x[path[k][0], path[k][1]] -= theta;
                }

                basis[si, sj] = true;
                basis[path[leave][0], path[leave][1]] = false;

                log.AppendLine("Выводим из базиса " + RowName(p, path[leave][0]) + "-" + ColName(p, path[leave][1]) +
                               ". Стоимость после итерации: " + TotalCost(p, x));
                log.AppendLine();
                iter++;
            }
            return x;
        }

        private static bool FindCycle(bool[,] basis, int m, int n, int si, int sj,
                                      List<int[]> path, bool horizontal)
        {
            int[] last = path[path.Count - 1];
            int i = last[0];
            int j = last[1];

            if (horizontal)
            {
                for (int jj = 0; jj < n; jj++)
                {
                    if (jj == j) continue;
                    if (i == si && jj == sj && path.Count >= 4 && path.Count % 2 == 0) return true;
                    if (basis[i, jj] && !InPath(path, i, jj))
                    {
                        path.Add(new int[] { i, jj });
                        if (FindCycle(basis, m, n, si, sj, path, false)) return true;
                        path.RemoveAt(path.Count - 1);
                    }
                }
            }
            else
            {
                for (int ii = 0; ii < m; ii++)
                {
                    if (ii == i) continue;
                    if (ii == si && j == sj && path.Count >= 4 && path.Count % 2 == 0) return true;
                    if (basis[ii, j] && !InPath(path, ii, j))
                    {
                        path.Add(new int[] { ii, j });
                        if (FindCycle(basis, m, n, si, sj, path, true)) return true;
                        path.RemoveAt(path.Count - 1);
                    }
                }
            }
            return false;
        }

        private static bool InPath(List<int[]> path, int i, int j)
        {
            for (int k = 0; k < path.Count; k++)
                if (path[k][0] == i && path[k][1] == j) return true;
            return false;
        }

        // ---------- вспомогательное ----------

        public static int TotalCost(Problem p, int[,] x)
        {
            int s = 0;
            for (int i = 0; i < p.M; i++)
                for (int j = 0; j < p.N; j++)
                    s += p.C[i, j] * x[i, j];
            return s;
        }

        public static string RowName(Problem p, int i)
        {
            if (p.FakeRow && i == p.M - 1) return "Фикт.";
            return "A" + (i + 1);
        }

        public static string ColName(Problem p, int j)
        {
            if (p.FakeCol && j == p.N - 1) return "Фикт.";
            return "B" + (j + 1);
        }

        private const int W = 8;

        public static string CostTable(Problem p)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(ColName(p, j).PadLeft(W));
            sb.AppendLine("Запасы".PadLeft(W));
            for (int i = 0; i < p.M; i++)
            {
                sb.Append(RowName(p, i).PadRight(W));
                for (int j = 0; j < p.N; j++) sb.Append(p.C[i, j].ToString().PadLeft(W));
                sb.AppendLine(p.A[i].ToString().PadLeft(W));
            }
            sb.Append("Потр.".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(p.B[j].ToString().PadLeft(W));
            sb.AppendLine();
            return sb.ToString();
        }

        // "-" в клетке: перевозки нет и клетка не базисная;
        // "0" в клетке: базисный ноль (вырожденный план)
        public static string PlanTable(Problem p, int[,] x, bool[,] basis)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(ColName(p, j).PadLeft(W));
            sb.AppendLine("Запасы".PadLeft(W));
            for (int i = 0; i < p.M; i++)
            {
                sb.Append(RowName(p, i).PadRight(W));
                for (int j = 0; j < p.N; j++)
                {
                    string s;
                    if (x[i, j] != 0 || basis[i, j]) s = x[i, j].ToString();
                    else s = "-";
                    sb.Append(s.PadLeft(W));
                }
                sb.AppendLine(p.A[i].ToString().PadLeft(W));
            }
            sb.Append("Потр.".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(p.B[j].ToString().PadLeft(W));
            sb.AppendLine();
            return sb.ToString();
        }

        // план + потенциалы: столбец u справа, строка v снизу
        public static string PotentialTable(Problem p, int[,] x, bool[,] basis, int[] u, int[] v)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(ColName(p, j).PadLeft(W));
            sb.AppendLine("u".PadLeft(W));
            for (int i = 0; i < p.M; i++)
            {
                sb.Append(RowName(p, i).PadRight(W));
                for (int j = 0; j < p.N; j++)
                {
                    string s = (x[i, j] != 0 || basis[i, j]) ? x[i, j].ToString() : "-";
                    sb.Append(s.PadLeft(W));
                }
                sb.AppendLine(u[i].ToString().PadLeft(W));
            }
            sb.Append("v".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(v[j].ToString().PadLeft(W));
            sb.AppendLine();
            return sb.ToString();
        }

        // оценки c - u - v для свободных клеток; "-" у базисных; "*" у вводимой клетки
        public static string DeltaTable(Problem p, bool[,] basis, int[] u, int[] v, int si, int sj)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(ColName(p, j).PadLeft(W));
            sb.AppendLine();
            for (int i = 0; i < p.M; i++)
            {
                sb.Append(RowName(p, i).PadRight(W));
                for (int j = 0; j < p.N; j++)
                {
                    string s;
                    if (basis[i, j]) s = "-";
                    else s = (p.C[i, j] - u[i] - v[j]).ToString();
                    if (i == si && j == sj) s += "*";
                    sb.Append(s.PadLeft(W));
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }

        // план с отметками цикла: "+" и "-" рядом со значением клетки
        public static string CycleTable(Problem p, int[,] x, bool[,] basis, List<int[]> path)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append("".PadRight(W));
            for (int j = 0; j < p.N; j++) sb.Append(ColName(p, j).PadLeft(W));
            sb.AppendLine();
            for (int i = 0; i < p.M; i++)
            {
                sb.Append(RowName(p, i).PadRight(W));
                for (int j = 0; j < p.N; j++)
                {
                    string s = (x[i, j] != 0 || basis[i, j]) ? x[i, j].ToString() : "-";
                    for (int k = 0; k < path.Count; k++)
                    {
                        if (path[k][0] == i && path[k][1] == j)
                        {
                            s = x[i, j].ToString() + (k % 2 == 0 ? "+" : "-");
                            break;
                        }
                    }
                    sb.Append(s.PadLeft(W));
                }
                sb.AppendLine();
            }
            return sb.ToString();
        }
    }
}
