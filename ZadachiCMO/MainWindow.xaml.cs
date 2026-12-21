using System;
using System.Globalization;
using System.Text;
using System.Windows;
using System.Windows.Controls;

namespace ZadachiCMO
{
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
        }

        private void CbMuMode_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LblMu == null || TbMu == null || TimePanel == null) return;

            if (CbMuMode.SelectedIndex == 0)
            {
                TimePanel.Visibility = Visibility.Collapsed;
                LblMu.Visibility = Visibility.Visible;
                TbMu.Visibility = Visibility.Visible;
                LblMu.Text = "Интенсивность обслуживания одного канала mu (заявок/час):";
                TbMu.Text = "10";
            }
            else
            {
                TimePanel.Visibility = Visibility.Visible;
                LblMu.Visibility = Visibility.Collapsed;
                TbMu.Visibility = Visibility.Collapsed;
            }
        }

        private void BtnCalc_Click(object sender, RoutedEventArgs e)
        {
            try
            {
                int c = int.Parse(TbC.Text.Trim());
                int K = 0;
                int.TryParse(TbK.Text.Trim(), out K);

                // lambda: ввод + приведение к "заявок/час"
                double lambdaInput = Parse(TbLambda.Text);
                string lambdaUnit = (CbLambdaUnit.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "заявок/час";
                double lambda = ConvertRateToPerHour(lambdaInput, lambdaUnit);

                double mu;
                string muInfo = "";

                if (CbMuMode.SelectedIndex == 0)
                {
                    mu = Parse(TbMu.Text); // уже заявок/час
                }
                else
                {
                    double t = Parse(TbTime.Text);
                    string unit = (CbTimeUnit.SelectedItem as ComboBoxItem)?.Content.ToString() ?? "мин";

                    if (t <= 0) throw new Exception("Время обслуживания должно быть > 0");

                    double hours = ConvertTimeToHours(t, unit);
                    mu = 1.0 / hours;

                    muInfo = $"   (t = {Fmt(t)} {unit} -> mu = {Fmt(mu)} заявок/час)";
                }

                int typeIdx = CbType.SelectedIndex;

                if (lambda <= 0 || mu <= 0)
                    throw new Exception("lambda и mu должны быть > 0");

                var sb = new StringBuilder();
                sb.AppendLine($"Тип СМО: {((ComboBoxItem)CbType.SelectedItem).Content}");
                sb.AppendLine($"c = {c},  lambda = {Fmt(lambda)} заявок/час,  mu = {Fmt(mu)} заявок/час");
                if (lambdaUnit != "заявок/час")
                    sb.AppendLine($"   (lambda введена как {Fmt(lambdaInput)} {lambdaUnit} -> {Fmt(lambda)} заявок/час)");
                if (!string.IsNullOrEmpty(muInfo))
                    sb.AppendLine(muInfo);
                sb.AppendLine();

                switch (typeIdx)
                {
                    case 0:
                        if (c <= 0) throw new Exception("Число каналов должно быть > 0");
                        SolveUnlimitedQueue(c, lambda, mu, sb);
                        break;

                    case 1:
                        if (c <= 0) throw new Exception("Число каналов должно быть > 0");
                        SolveLossSystem(c, lambda, mu, sb);
                        break;

                    case 2:
                        if (c <= 0) throw new Exception("Число каналов должно быть > 0");
                        if (K <= c) throw new Exception("Для ограниченной очереди K должно быть > c.");
                        SolveLimitedQueue(c, K, lambda, mu, sb);
                        break;

                    case 3:
                        if (c != 1) sb.AppendLine("Примечание: для одноканальной СМО c принудительно = 1.");
                        SolveUnlimitedQueue(1, lambda, mu, sb);
                        break;

                    case 4:
                        if (c != 1) sb.AppendLine("Примечание: для одноканальной СМО c принудительно = 1.");
                        SolveLossSystem(1, lambda, mu, sb);
                        break;

                    case 5:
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

        private double Parse(string s)
        {
            s = s.Trim().Replace('.', ',');
            if (double.TryParse(s, out double v)) return v;
            throw new Exception("Не число: " + s);
        }

        // Приведение интенсивности к "заявок/час"
        private double ConvertRateToPerHour(double value, string unit)
        {
            switch (unit)
            {
                case "заявок/час": return value;
                case "заявок/мин": return value * 60.0;
                case "заявок/сек": return value * 3600.0;
                case "заявок/сутки": return value / 24.0;
                default: return value;
            }
        }

        // Приведение времени обслуживания к часам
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

        private string Fmt(double v, int maxDigits = 4)
        {
            if (Math.Abs(v) < 1e-12) return "0";
            double r = Math.Round(v, maxDigits, MidpointRounding.AwayFromZero);
            return r.ToString("0.####", CultureInfo.CurrentCulture);
        }

        private string FmtP(double v)
        {
            string val = Fmt(v, 4);
            string pct = Fmt(v * 100, 2);
            return $"{val} ({pct} %)";
        }

        // =====================================================
        // M/M/c/беск — неограниченная очередь
        // =====================================================
        private void SolveUnlimitedQueue(int c, double lambda, double mu, StringBuilder sb)
        {
            double rho = lambda / mu;
            double utilization = lambda / (c * mu);

            sb.AppendLine($"Приведённая интенсивность rho = lambda/mu = {Fmt(rho)}");
            sb.AppendLine($"Загрузка канала rho/c = {Fmt(utilization)}");

            if (utilization >= 1.0)
            {
                sb.AppendLine("ВНИМАНИЕ: lambda >= c*mu - система перегружена, стационарный режим не существует.");
                return;
            }

            double sum = 0;
            double fact = 1;
            for (int k = 0; k <= c - 1; k++)
            {
                if (k > 0) fact *= k;
                sum += Math.Pow(rho, k) / fact;
            }
            fact *= c;
            double lastTerm = Math.Pow(rho, c) / (fact * (1 - rho / c));
            double P0 = 1.0 / (sum + lastTerm);

            double Pw = lastTerm * P0;
            double Lq = Pw * utilization / (1 - utilization);
            double Wq = Lq / lambda;
            double Ls = Lq + rho;
            double Ws = Wq + 1.0 / mu;

            sb.AppendLine();
            sb.AppendLine("=== Результаты ===");
            sb.AppendLine($"P0 (система пуста)               = {FmtP(P0)}");
            sb.AppendLine($"Pw (вероятность ожидания)        = {FmtP(Pw)}");
            sb.AppendLine($"Вероятность немедленного обслуж. = {FmtP(1 - Pw)}");
            sb.AppendLine($"Средняя длина очереди Lq         = {Fmt(Lq)}");
            sb.AppendLine($"Среднее число в системе Ls       = {Fmt(Ls)}");

            AppendTime(sb, "Среднее время ожидания Wq", Wq);
            AppendTime(sb, "Среднее время в системе Ws", Ws);

            sb.AppendLine($"Среднее число занятых каналов    = {Fmt(rho)} (загрузка {Fmt(utilization * 100, 2)} %)");
        }

        // =====================================================
        // M/M/c/K — ограниченная очередь
        // =====================================================
        private void SolveLimitedQueue(int c, int K, double lambda, double mu, StringBuilder sb)
        {
            double rho = lambda / mu;

            double P0 = CalcP0_Limited(c, K, rho);
            double PK = ProbabilityK(c, K, rho) * P0;

            double Lq = 0;
            for (int k = c + 1; k <= K; k++)
                Lq += (k - c) * ProbabilityK(c, k, rho) * P0;

            double Ls = Lq + (rho * (1 - PK));
            double lambdaEff = lambda * (1 - PK);
            double Wq = Lq / lambdaEff;
            double Ws = Ls / lambdaEff;

            sb.AppendLine();
            sb.AppendLine("=== Результаты ===");
            sb.AppendLine($"P0 (система пуста)         = {FmtP(P0)}");
            sb.AppendLine($"P_отк (вероятность отказа) = {FmtP(PK)}");
            sb.AppendLine($"Относительная проп. спос.  = {FmtP(1 - PK)}");
            sb.AppendLine($"Абсолютная проп. спос.     = {Fmt(lambdaEff)} заявок/час");
            sb.AppendLine($"Средняя длина очереди Lq   = {Fmt(Lq)}");
            sb.AppendLine($"Среднее число в системе Ls = {Fmt(Ls)}");

            AppendTime(sb, "Среднее время ожидания Wq", Wq);
            AppendTime(sb, "Среднее время в системе Ws", Ws);
        }

        private static double CalcP0_Limited(int c, int K, double rho)
        {
            double sum = 0;
            double fact = 1;
            for (int k = 0; k <= c; k++)
            {
                if (k > 0) fact *= k;
                sum += Math.Pow(rho, k) / fact;
            }
            double cFact = fact;
            for (int k = c + 1; k <= K; k++)
                sum += Math.Pow(rho, k) / (cFact * Math.Pow(c, k - c));
            return 1.0 / sum;
        }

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
        // M/M/c/c — отказы
        // =====================================================
        private void SolveLossSystem(int c, double lambda, double mu, StringBuilder sb)
        {
            double rho = lambda / mu;

            double sum = 0;
            double fact = 1;
            for (int k = 0; k <= c; k++)
            {
                if (k > 0) fact *= k;
                sum += Math.Pow(rho, k) / fact;
            }
            double P0 = 1.0 / sum;

            double P_otk = ProbabilityK(c, c, rho) * P0;
            double q = 1 - P_otk;
            double A = lambda * q;
            double kAvg = A / mu;

            sb.AppendLine();
            sb.AppendLine("=== Результаты ===");
            sb.AppendLine($"P0 (все каналы свободны)      = {FmtP(P0)}");
            sb.AppendLine($"P_отк (вероятность отказа)    = {FmtP(P_otk)}");
            sb.AppendLine($"Вероятность обслуживания      = {FmtP(q)}");
            sb.AppendLine($"Относительная проп. спос.     = {FmtP(q)}");
            sb.AppendLine($"Абсолютная проп. спос. A      = {Fmt(A)} заявок/час");
            sb.AppendLine($"Среднее число занятых каналов = {Fmt(kAvg)}");

            AppendTime(sb, "Среднее время пребывания W (для обслуженных)", 1.0 / mu);
        }

        // =====================================================
        // Вывод времени: часы / минуты / секунды
        // =====================================================
        private void AppendTime(StringBuilder sb, string label, double hours)
        {
            double minutes = hours * 60.0;
            double seconds = hours * 3600.0;

            sb.AppendLine($"{label}:");
            sb.AppendLine($"    = {Fmt(hours, 6)} ч");
            sb.AppendLine($"    = {Fmt(minutes, 4)} мин");
            sb.AppendLine($"    = {Fmt(seconds, 2)} с");
        }
    }
}