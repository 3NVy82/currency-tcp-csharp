using System.Net.Sockets;
using System.Text;

namespace CurrencyClient
{
    public class CurrencyClientCore
    {
        TcpClient? tcp;
        StreamReader? reader;
        StreamWriter? writer;

        public bool IsConnected => tcp?.Connected == true;

        public async Task ConnectAsync(string host, int port)
        {
            tcp = new TcpClient();
            await tcp.ConnectAsync(host, port);
            var stream = tcp.GetStream();
            reader = new StreamReader(stream, Encoding.UTF8);
            writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };
        }

        public async Task<string?> AuthAsync(string login, string password)
        {
            await writer!.WriteLineAsync($"AUTH {login} {password}");
            return await reader!.ReadLineAsync();
        }

        public async Task<string?> RequestRateAsync(string c1, string c2)
        {
            await writer!.WriteLineAsync($"{c1} {c2}");
            return await reader!.ReadLineAsync();
        }

        public void Disconnect()
        {
            tcp?.Close();
            tcp = null;
            reader = null;
            writer = null;
        }
    }
}