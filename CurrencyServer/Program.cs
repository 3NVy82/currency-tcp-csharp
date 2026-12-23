using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;

class Program
{
    static TcpListener listener = null!;
    static ConcurrentDictionary<string, string> users = new();
    static ConcurrentDictionary<string, DateTime> banUntil = new();
    static ConcurrentDictionary<string, int> requestCount = new();
    static ConcurrentDictionary<string, int> sessionCount = new();

    static int maxRequestsPerSession = 5;
    static int maxClients = 3;

    static readonly Dictionary<(string, string), double> rates = new()
    {
        { ("USD","EUR"), 0.92 },
        { ("EUR","USD"), 1.09 },
        { ("USD","RUB"), 92.5 },
        { ("RUB","USD"), 0.011 },
        { ("EUR","RUB"), 100.3 },
        { ("RUB","EUR"), 0.010 },
    };

    static async Task Main()
    {
        users["admin"] = "admin";
        users["user1"] = "123";
        users["user2"] = "123";

        Console.WriteLine("Currency server started on port 5001");
        Console.WriteLine("Commands: /maxreq N, /maxcli N, /adduser login pass, /log");

        listener = new TcpListener(IPAddress.Any, 5001);
        listener.Start();

        _ = Task.Run(AdminConsole);

        while (true)
        {
            var tcp = await listener.AcceptTcpClientAsync();
            _ = Task.Run(() => HandleClient(tcp));
        }
    }

    static async Task AdminConsole()
    {
        while (true)
        {
            var cmd = Console.ReadLine();
            if (string.IsNullOrWhiteSpace(cmd)) continue;
            var parts = cmd.Split(' ', StringSplitOptions.RemoveEmptyEntries);

            switch (parts[0])
            {
                case "/maxreq" when parts.Length == 2:
                    maxRequestsPerSession = int.Parse(parts[1]);
                    Console.WriteLine($"max requests per session = {maxRequestsPerSession}");
                    break;

                case "/maxcli" when parts.Length == 2:
                    maxClients = int.Parse(parts[1]);
                    Console.WriteLine($"max clients = {maxClients}");
                    break;

                case "/adduser" when parts.Length == 3:
                    users[parts[1]] = parts[2];
                    Console.WriteLine($"added user {parts[1]}");
                    break;

                case "/log":
                    Console.WriteLine("--- USERS ---");
                    foreach (var u in users) Console.WriteLine($"{u.Key} : {u.Value}");
                    Console.WriteLine("--- BANS ---");
                    foreach (var b in banUntil) Console.WriteLine($"{b.Key} until {b.Value:HH:mm:ss}");
                    break;

                default:
                    Console.WriteLine("unknown command");
                    break;
            }
        }
    }

    static async Task HandleClient(TcpClient tcp)
    {
        var stream = tcp.GetStream();
        var reader = new StreamReader(stream, Encoding.UTF8);
        var writer = new StreamWriter(stream, Encoding.UTF8) { AutoFlush = true };

        var remote = tcp.Client.RemoteEndPoint?.ToString() ?? "unknown";
        Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] CONNECT {remote}");

        if (sessionCount.Count >= maxClients)
        {
            await writer.WriteLineAsync("BUSY");
            Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] REJECT {remote} (max clients)");
            tcp.Close();
            return;
        }

        string? login = null;

        try
        {
            while (true)
            {
                var line = await reader.ReadLineAsync();
                if (line == null) break;

                var parts = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length == 0) continue;

                if (login == null)
                {
                    if (parts[0] != "AUTH" || parts.Length != 3)
                    {
                        await writer.WriteLineAsync("ERR AUTH required");
                        continue;
                    }

                    var user = parts[1];
                    var pass = parts[2];

                    if (banUntil.TryGetValue(user, out var until) && DateTime.Now < until)
                    {
                        await writer.WriteLineAsync($"ERR banned until {until:HH:mm:ss}");
                        continue;
                    }

                    if (!users.TryGetValue(user, out var stored) || stored != pass)
                    {
                        await writer.WriteLineAsync("ERR bad credentials");
                        continue;
                    }

                    login = user;
                    sessionCount[login] = 0;
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] LOGIN {login} ({remote})");
                    await writer.WriteLineAsync("OK");
                    continue;
                }

                if (parts.Length != 2)
                {
                    await writer.WriteLineAsync("ERR format: CUR1 CUR2");
                    continue;
                }

                sessionCount[login]++;
                if (sessionCount[login] > maxRequestsPerSession)
                {
                    await writer.WriteLineAsync("LIMIT");
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] LIMIT {login} (session)");
                    banUntil[login] = DateTime.Now.AddMinutes(1);
                    break;
                }

                var c1 = parts[0].ToUpper();
                var c2 = parts[1].ToUpper();
                if (rates.TryGetValue((c1, c2), out var rate))
                {
                    await writer.WriteLineAsync(rate.ToString("0.0000"));
                    Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] RATE {login}: {c1}/{c2} = {rate:0.0000}");
                }
                else
                {
                    await writer.WriteLineAsync("ERR unknown pair");
                }
            }
        }
        catch { }
        finally
        {
            if (login != null)
            {
                sessionCount.TryRemove(login, out _);
                Console.WriteLine($"[{DateTime.Now:HH:mm:ss}] DISCONNECT {login} ({remote})");
            }
            tcp.Close();
        }
    }
}