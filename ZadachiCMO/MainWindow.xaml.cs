using System;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ZadachiCMO
{
    // =========================================================
    // Главное окно: ввод параметров СМО и вывод результатов
    // =========================================================
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        // -----------------------------------------------------
        // Переключение способа задания mu:
        //   0 — напрямую (с выбором единиц)
        //   1 — через время обслуживания t
        // -----------------------------------------------------
        private void CbMuMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LblMu == null || TbMu == null || TimePanel == null || MuPanel == null) return;

            if (CbMuMode.SelectedIndex == 0)
            {
                MuPanel.Visibility = Visibility.Visible;    // показываем поле mu
                TimePanel.Visibility = Visibility.Collapsed;
            }
            else
            {
                MuPanel.Visibility = Visibility.Collapsed;
                TimePanel.Visibility = Visibility.Visible;  // показываем поле t
            }
        }

        // -----------------------------------------------------
        // Основной расчёт по нажатию кнопки
        // -----------------------------------------------------
        private void BtnCalc_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int c = int.Parse(TbC.Text.Trim());          // число каналов
                int K = 0;
                int.TryParse(TbK.Text.Trim(), out K);         // ёмкость (для ограниченной очереди)

                // --- lambda: ввод + единицы + перевод в "заявок/час" ---
                double lambdaInput = Parse(TbLambda.Text);
                string lambdaUnit = (CbLambdaUnit.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "заявок/час";
                double lambda = ConvertRateToPerHour(lambdaInput, lambdaUnit);

                // --- mu: либо напрямую, либо через время t ---
                double mu;
                string muInfo = "";

                if (CbMuMode.SelectedIndex == 0)
                {
                    double muInput = Parse(TbMu.Text);
                    string muUnit = (CbMuUnit.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "заявок/час";
                    mu = ConvertRateToPerHour(muInput, muUnit);

                    if (muUnit != "заявок/час")
                        muInfo = $"   (mu введена как {Fmt(muInput)} {muUnit} -> {Fmt(mu)} заявок/час)";
                }
                else
                {
                    double t = Parse(TbTime.Text);
                    string unit = (CbTimeUnit.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "мин";

                    if (t <= 0) throw new Exception("Время обслуживания должно быть > 0");

                    double hours = ConvertTimeToHours(t, unit);
                    mu = 1.0 / hours;                      // mu = 1 / среднее время обслуживания

                    muInfo = $"   (t = {Fmt(t)} {unit} -> mu = {Fmt(mu)} заявок/час)";
                }

                int typeIdx = CbType.SelectedIndex;       // выбранный тип СМО

                if (lambda <= 0 || mu <= 0)
                    throw new Exception("lambda и mu должны быть > 0");

                // ---------- Формирование шапки результата ----------
                var sb = new StringBuilder();
                sb.AppendLine($"Тип СМО: {((ComboBoxItem)CbType.SelectedItem).Content}");
                sb.AppendLine($"c = {c},  lambda = {Fmt(lambda)} заявок/час,  mu = {Fmt(mu)} заявок/час");
                if (lambdaUnit != "заявок/час")
                    sb.AppendLine($"   (lambda введена как {Fmt(lambdaInput)} {lambdaUnit} -> {Fmt(lambda)} заявок/час)");
                if (!string.IsNullOrEmpty(muInfo))
                    sb.AppendLine(muInfo);
                sb.AppendLine();

                // ---------- Выбор алгоритма по типу СМО ----------
                switch (typeIdx)
                {
                    case 0: // M/M/c/беск
                        if (c <= 0) throw new Exception("Число каналов должно быть > 0");
                        SolveUnlimitedQueue(c, lambda, mu, sb);
                        break;

                    case 1: // M/M/c/c — с отказами
                        if (c <= 0) throw new Exception("Число каналов должно быть > 0");
                        SolveLossSystem(c, lambda, mu, sb);
                        break;

                    case 2: // M/M/c/K — ограниченная очередь
                        if (c <= 0) throw new Exception("Число каналов должно быть > 0");
                        if (K <= c) throw new Exception("Для ограниченной очереди K должно быть > c.");
                        SolveLimitedQueue(c, K, lambda, mu, sb);
                        break;

                    case 3: // M/M/1/беск — одноканальная с очередью
                        if (c != 1) sb.AppendLine("Примечание: для одноканальной СМО c принудительно = 1.");
                        SolveUnlimitedQueue(1, lambda, mu, sb);
                        break;

                    case 4: // M/M/1/1 — одноканальная с отказами
                        if (c != 1) sb.AppendLine("Примечание: для одноканальной СМО c принудительно = 1.");
                        SolveLossSystem(1, lambda, mu, sb);
                        break;

                    case 5: // M/M/1/K — одноканальная с ограниченной очередью
                        if (c != 1) sb.AppendLine("Примечание: для одноканальной СМО c принудительно = 1.");
                        if (K <= 1) throw new Exception("Для ограниченной очереди K должно быть > 1 (c = 1).");
                        SolveLimitedQueue(1, K, lambda, mu, sb);
                        break;
                }

                TbResult.Text = sb.ToString();
            }
            catch (Exception ex)
            {
                MessageBox.Show("Ошибка: " + ex.Message);
            }
        }

        // -----------------------------------------------------
        // Парсинг числа (поддержка точки и запятой)
        // -----------------------------------------------------
        private double Parse(string s)
        {
            s = s.Trim().Replace('.', ',');
            if (double.TryParse(s, out double v)) return v;
            throw new Exception("Не число: " + s);
        }

        // -----------------------------------------------------
        // Приведение интенсивности (lambda, mu) к "заявок/час"
        // -----------------------------------------------------
        private double ConvertRateToPerHour(double value, string unit)
        {
            switch (unit)
            {
                case "заявок/час": return value;           // уже в час
                case "заявок/мин": return value * 60.0;    // из мин в час
                case "заявок/сек": return value * 3600.0;  // из сек в час
                case "заявок/сутки": return value / 24.0;  // из суток в час
                default: return value;
            }
        }

        // -----------------------------------------------------
        // Приведение времени обслуживания к часам
        // -----------------------------------------------------
        private double ConvertTimeToHours(double value, string unit)
        {
            switch (unit)
            {
                case "сек": return value / 3600.0;
                case "мин": return value / 60.0;
                case "час": return value;
                case "сутки": return value * 24.0;
                default: return value / 60.0;
            }
        }

        // -----------------------------------------------------
        // Умное форматирование числа (без хвостовых нулей)
        // -----------------------------------------------------
        private string Fmt(double v, int maxDigits = 4)
        {
            if (Math.Abs(v) < 1e-12) return "0";
            double r = Math.Round(v, maxDigits, MidpointRounding.AwayFromZero);
            return r.ToString("0.####", CultureInfo.CurrentCulture);
        }

        // -----------------------------------------------------
        // Вероятность + процент: "0,2857 (28,57 %)"
        // -----------------------------------------------------
        private string FmtP(double v)
        {
            string val = Fmt(v, 4);
            string pct = Fmt(v * 100, 2);
            return $"{val} ({pct} %)";
        }

        // -----------------------------------------------------
        // Строка "a^k" для подстановки в формулу
        // -----------------------------------------------------
        private string PowStr(double a, int k)
        {
            return $"{Fmt(a)}^{k}";
        }

        // -----------------------------------------------------
        // Факториал
        // -----------------------------------------------------
        private static double Factorial(int n)
        {
            double f = 1;
            for (int i = 1; i <= n; i++) f *= i;
            return f;
        }

        // =====================================================
        // M/M/c/беск — многоканальная СМО с неограниченной очередью
        // =====================================================
        private void SolveUnlimitedQueue(int c, double lambda, double mu, StringBuilder sb)
        {
            double rho = lambda / mu;                  // приведённая интенсивность
            double utilization = lambda / (c * mu);    // загрузка на один канал

            sb.AppendLine("=== Пошаговое решение ===");
            sb.AppendLine($"rho = lambda/mu = {Fmt(lambda)} / {Fmt(mu)} = {Fmt(rho)}");
            sb.AppendLine($"rho/c = {Fmt(rho)} / {c} = {Fmt(utilization)}");

            // условие существования стационарного режима
            if (utilization >= 1.0)
            {
                sb.AppendLine("ВНИМАНИЕ: система перегружена, стационарного режима нет.");
                return;
            }

            // ---------- P0: вероятность простоя ----------
            var parts = new StringBuilder();
            double sum = 0;
            double fact = 1;
            for (int k = 0; k <= c - 1; k++)
            {
                if (k > 0) fact *= k;
                double term = Math.Pow(rho, k) / fact;
                sum += term;
                if (k > 0) parts.Append(" + ");
                parts.Append($"{PowStr(rho, k)}/{Fmt(fact)}");
            }
            fact *= c;                                 // c!
            double lastTerm = Math.Pow(rho, c) / (fact * (1 - rho / c));
            parts.Append($" + {PowStr(rho, c)}/({Fmt(fact)}*(1 - {Fmt(rho)}/{c}))");

            double denom = sum + lastTerm;
            double P0 = 1.0 / denom;

            sb.AppendLine($"P0 = 1 / ( {parts} )");
            sb.AppendLine($"   = 1 / {Fmt(denom)} = {Fmt(P0)}");

            // ---------- Pw: вероятность ожидания (все каналы заняты) ----------
            double Pw = lastTerm * P0;
            sb.AppendLine($"Pw = ( {PowStr(rho, c)} / ({Fmt(fact)}*(1 - {Fmt(rho)}/{c})) ) * {Fmt(P0)} = {Fmt(Pw)}");

            // ---------- Lq: средняя длина очереди ----------
            double Lq = Pw * utilization / (1 - utilization);
            sb.AppendLine($"Lq = {Fmt(Pw)} * {Fmt(utilization)} / (1 - {Fmt(utilization)}) = {Fmt(Lq)}");

            // ---------- Wq: среднее время ожидания ----------
            double Wq = Lq / lambda;
            sb.AppendLine($"Wq = {Fmt(Lq)} / {Fmt(lambda)} = {Fmt(Wq)} час");

            // ---------- Ls: среднее число заявок в системе ----------
            double Ls = Lq + rho;
            sb.AppendLine($"Ls = {Fmt(Lq)} + {Fmt(rho)} = {Fmt(Ls)}");

            // ---------- Ws: среднее время пребывания в системе ----------
            double Ws = Wq + 1.0 / mu;
            sb.AppendLine($"Ws = {Fmt(Wq)} + 1/{Fmt(mu)} = {Fmt(Ws)} час");

            sb.AppendLine();
            sb.AppendLine("=== Результаты ===");
            sb.AppendLine($"Вероятность простоя системы (P0)                         = {FmtP(P0)}");
            sb.AppendLine($"Вероятность ожидания в очереди (Pw)                      = {FmtP(Pw)}");
            sb.AppendLine($"Вероятность немедленного обслуживания (1 - Pw)           = {FmtP(1 - Pw)}");
            sb.AppendLine($"Средняя длина очереди (Lq)                               = {Fmt(Lq)}");
            sb.AppendLine($"Среднее число заявок в системе (Ls)                      = {Fmt(Ls)}");
            AppendTime(sb, "Среднее время ожидания в очереди (Wq)", Wq);
            AppendTime(sb, "Среднее время пребывания заявки в системе (Ws)", Ws);
            sb.AppendLine($"Среднее число занятых каналов (rho)                      = {Fmt(rho)} (загрузка {Fmt(utilization * 100, 2)} %)");
        }

        // =====================================================
        // M/M/c/K — многоканальная СМО с ограниченной очередью
        // (ёмкость системы K: обслуживаемые + ожидающие)
        // =====================================================
        private void SolveLimitedQueue(int c, int K, double lambda, double mu, StringBuilder sb)
        {
            double rho = lambda / mu;

            sb.AppendLine("=== Пошаговое решение ===");
            sb.AppendLine($"rho = lambda/mu = {Fmt(lambda)} / {Fmt(mu)} = {Fmt(rho)}");

            // ---------- P0: вероятность простоя ----------
            double sum = 0;
            double fact = 1;
            var parts = new StringBuilder();
            for (int k = 0; k <= c; k++)
            {
                if (k > 0) fact *= k;
                double term = Math.Pow(rho, k) / fact;
                sum += term;
                if (k > 0) parts.Append(" + ");
                parts.Append($"{PowStr(rho, k)}/{Fmt(fact)}");
            }
            double cFact = fact;                       // c!
            for (int k = c + 1; k <= K; k++)
            {
                double term = Math.Pow(rho, k) / (cFact * Math.Pow(c, k - c));
                sum += term;
                parts.Append($" + {PowStr(rho, k)}/({Fmt(cFact)}*{PowStr(c, k - c)})");
            }
            double P0 = 1.0 / sum;

            sb.AppendLine($"P0 = 1 / ( {parts} ) = 1 / {Fmt(sum)} = {Fmt(P0)}");

            // ---------- P_отк: вероятность отказа (система заполнена) ----------
            double factorK = ProbabilityK(c, K, rho);
            double PK = factorK * P0;
            sb.AppendLine($"P_отк = {Fmt(factorK)} * {Fmt(P0)} = {Fmt(PK)}");

            // ---------- Q: относительная пропускная способность ----------
            double Q = 1 - PK;
            double lambdaEff = lambda * Q;             // абсолютная пропускная способность
            sb.AppendLine($"Q = 1 - {Fmt(PK)} = {Fmt(Q)}");
            sb.AppendLine($"A = {Fmt(lambda)} * {Fmt(Q)} = {Fmt(lambdaEff)} заявок/час");

            // ---------- Lq: средняя длина очереди ----------
            double Lq = 0;
            var lqParts = new StringBuilder();
            for (int k = c + 1; k <= K; k++)
            {
                double pk = ProbabilityK(c, k, rho) * P0;   // вероятность состояния с k заявками
                double term = (k - c) * pk;                 // в очереди (k - c) заявок
                Lq += term;
                if (lqParts.Length > 0) lqParts.Append(" + ");
                lqParts.Append($"({k - c})*{Fmt(pk)}");
            }
            sb.AppendLine($"Lq = {lqParts} = {Fmt(Lq)}");

            // ---------- Ls: среднее число заявок в системе ----------
            double Ls = Lq + rho * (1 - PK);
            sb.AppendLine($"Ls = {Fmt(Lq)} + {Fmt(rho)}*(1 - {Fmt(PK)}) = {Fmt(Ls)}");

            // ---------- Wq, Ws: времена ----------
            double Wq = Lq / lambdaEff;
            sb.AppendLine($"Wq = {Fmt(Lq)} / {Fmt(lambdaEff)} = {Fmt(Wq)} час");

            double Ws = Ls / lambdaEff;
            sb.AppendLine($"Ws = {Fmt(Ls)} / {Fmt(lambdaEff)} = {Fmt(Ws)} час");

            sb.AppendLine();
            sb.AppendLine("=== Результаты ===");
            sb.AppendLine($"Вероятность простоя системы (P0)                         = {FmtP(P0)}");
            sb.AppendLine($"Вероятность отказа (P_отк)                               = {FmtP(PK)}");
            sb.AppendLine($"Относительная пропускная способность (Q)                 = {FmtP(Q)}");
            sb.AppendLine($"Абсолютная пропускная способность (A)                    = {Fmt(lambdaEff)} заявок/час");
            sb.AppendLine($"Средняя длина очереди (Lq)                               = {Fmt(Lq)}");
            sb.AppendLine($"Среднее число заявок в системе (Ls)                      = {Fmt(Ls)}");
            AppendTime(sb, "Среднее время ожидания в очереди (Wq)", Wq);
            AppendTime(sb, "Среднее время пребывания заявки в системе (Ws)", Ws);

            // ---------- Блок использованных формул ----------
            sb.AppendLine();
            sb.AppendLine("=== Использованные формулы ===");
            sb.AppendLine("rho = lambda / mu");
            sb.AppendLine("P0 = 1 / [ sum_(k=0..c) rho^k/k! + sum_(k=c+1..K) rho^k/(c!*c^(k-c)) ]");
            sb.AppendLine("P_отк = rho^K/(c!*c^(K-c)) * P0");
            sb.AppendLine("Q = 1 - P_отк");
            sb.AppendLine("A = lambda * Q");
            sb.AppendLine("Lq = sum_(k=c+1..K) (k-c) * rho^k/(c!*c^(k-c)) * P0");
            sb.AppendLine("Ls = Lq + rho*(1 - P_отк)");
            sb.AppendLine("Wq = Lq / A");
            sb.AppendLine("Ws = Ls / A");
        }

        // -----------------------------------------------------
        // Вероятность состояния k (без P0):
        //   если k <= c : rho^k / k!
        //   если k >  c : rho^k / (c! * c^(k-c))
        // -----------------------------------------------------
        private static double ProbabilityK(int c, int K, double rho)
        {
            double fact = 1;
            if (K <= c)
            {
                for (int i = 1; i <= K; i++) fact *= i;
                return Math.Pow(rho, K) / fact;
            }
            else
            {
                for (int i = 1; i <= c; i++) fact *= i;
                return Math.Pow(rho, K) / (fact * Math.Pow(c, K - c));
            }
        }

        // =====================================================
        // M/M/c/c — многоканальная СМО с отказами (без очереди)
        // =====================================================
        private void SolveLossSystem(int c, double lambda, double mu, StringBuilder sb)
        {
            double rho = lambda / mu;

            sb.AppendLine("=== Пошаговое решение ===");
            sb.AppendLine($"rho = lambda/mu = {Fmt(lambda)} / {Fmt(mu)} = {Fmt(rho)}");

            // ---------- P0: вероятность простоя ----------
            double sum = 0;
            double fact = 1;
            var parts = new StringBuilder();
            for (int k = 0; k <= c; k++)
            {
                if (k > 0) fact *= k;
                double term = Math.Pow(rho, k) / fact;
                sum += term;
                if (k > 0) parts.Append(" + ");
                parts.Append($"{PowStr(rho, k)}/{Fmt(fact)}");
            }
            double P0 = 1.0 / sum;

            sb.AppendLine($"P0 = 1 / ( {parts} ) = 1 / {Fmt(sum)} = {Fmt(P0)}");

            // ---------- P_отк: вероятность отказа (все каналы заняты) ----------
            double factorC = ProbabilityK(c, c, rho);
            double P_otk = factorC * P0;
            sb.AppendLine($"P_отк = ( {PowStr(rho, c)} / {Fmt(Factorial(c))} ) * {Fmt(P0)} = {Fmt(P_otk)}");

            // ---------- q, A, k_ср ----------
            double q = 1 - P_otk;
            sb.AppendLine($"q = 1 - {Fmt(P_otk)} = {Fmt(q)}");

            double A = lambda * q;
            sb.AppendLine($"A = {Fmt(lambda)} * {Fmt(q)} = {Fmt(A)} заявок/час");

            double kAvg = A / mu;
            sb.AppendLine($"k_ср = {Fmt(A)} / {Fmt(mu)} = {Fmt(kAvg)}");

            sb.AppendLine();
            sb.AppendLine("=== Результаты ===");
            sb.AppendLine($"Вероятность простоя системы (P0)                         = {FmtP(P0)}");
            sb.AppendLine($"Вероятность отказа (P_отк)                               = {FmtP(P_otk)}");
            sb.AppendLine($"Вероятность обслуживания (q)                             = {FmtP(q)}");
            sb.AppendLine($"Относительная пропускная способность (q)                 = {FmtP(q)}");
            sb.AppendLine($"Абсолютная пропускная способность (A)                    = {Fmt(A)} заявок/час");
            sb.AppendLine($"Среднее число занятых каналов (k_ср)                     = {Fmt(kAvg)}");
            AppendTime(sb, "Среднее время пребывания заявки в системе (W)", 1.0 / mu);

            // ---------- Блок использованных формул ----------
            sb.AppendLine();
            sb.AppendLine("=== Использованные формулы ===");
            sb.AppendLine("rho = lambda / mu");
            sb.AppendLine("P0 = 1 / sum_(k=0..c) rho^k/k!");
            sb.AppendLine("P_отк = rho^c/c! * P0");
            sb.AppendLine("q = 1 - P_отк");
            sb.AppendLine("A = lambda * q");
            sb.AppendLine("k_ср = A / mu");
            sb.AppendLine("W = 1 / mu (для обслуженных заявок)");
        }

        // =====================================================
        // Вывод времени в четырёх единицах
        // hours — время в часах
        // =====================================================
        private void AppendTime(StringBuilder sb, string label, double hours)
        {
            double days = hours / 24.0;        // суток
            double minutes = hours * 60.0;     // минут
            double seconds = hours * 3600.0;   // секунд

            sb.AppendLine($"{label}:");
            sb.AppendLine($"    = {Fmt(days, 6)} сут");
            sb.AppendLine($"    = {Fmt(hours, 6)} ч");
            sb.AppendLine($"    = {Fmt(minutes, 4)} мин");
            sb.AppendLine($"    = {Fmt(seconds, 2)} с");
        }
    }
}