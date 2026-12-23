namespace CurrencyClient
{
    public partial class Form1 : Form
    {
        CurrencyClientCore core = new();

        TextBox txtLogin = new() { Left = 10, Top = 10, Width = 100, Text = "user1" };
        TextBox txtPassword = new() { Left = 115, Top = 10, Width = 100, Text = "123" };
        Button btnConnect = new() { Left = 220, Top = 8, Width = 120, Text = "Подключиться" };

        TextBox txtFrom = new() { Left = 10, Top = 45, Width = 80, Text = "USD" };
        TextBox txtTo = new() { Left = 95, Top = 45, Width = 80, Text = "EUR" };
        Button btnRate = new() { Left = 180, Top = 43, Width = 120, Text = "Получить курс" };

        RichTextBox rtbLog = new() { Left = 10, Top = 80, Width = 500, Height = 260, ReadOnly = true };

        public Form1()
        {
            InitializeComponent();
            Text = "Currency Client";
            Width = 540;
            Height = 390;

            Controls.AddRange(new Control[] { txtLogin, txtPassword, btnConnect, txtFrom, txtTo, btnRate, rtbLog });

            btnConnect.Click += async (s, e) => await Connect();
            btnRate.Click += async (s, e) => await GetRate();
        }

        private async Task Connect()
        {
            try
            {
                await core.ConnectAsync("127.0.0.1", 5001);
                var res = await core.AuthAsync(txtLogin.Text, txtPassword.Text);

                if (res == "OK")
                {
                    rtbLog.AppendText("Успешная авторизация\n");
                    btnRate.Enabled = true;
                }
                else
                {
                    rtbLog.AppendText($"Ошибка авторизации: {res}\n");
                    core.Disconnect();
                }
            }
            catch (Exception ex)
            {
                rtbLog.AppendText($"Ошибка подключения: {ex.Message}\n");
            }
        }

        private async Task GetRate()
        {
            if (!core.IsConnected)
            {
                rtbLog.AppendText("Нет подключения\n");
                return;
            }

            var res = await core.RequestRateAsync(txtFrom.Text, txtTo.Text);

            if (res == "LIMIT")
            {
                rtbLog.AppendText("Лимит запросов исчерпан, соединение разорвано\n");
                core.Disconnect();
                return;
            }

            rtbLog.AppendText($"{txtFrom.Text}/{txtTo.Text} = {res}\n");
        }
    }
}