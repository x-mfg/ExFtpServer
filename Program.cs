using System.IO;
using System.Net.Sockets;
using System.Net;
using ExFtpServer.Utils;
using ExFtpServer;

//// Config
string logReportPath = @$"C:\ProgramData\Excellerant\TempReportData\";
string logReportTime = @$"_FtpLog_{DateTime.Now:yyyyMMdd_HHmmss}.txt";
string readPort;
int Port;
string MachineName;
string FullLogName;
string programPath;

Console.WriteLine("Welcome to, Basic FTP Server! :)");
Console.WriteLine("What port should we use? [21]");
readPort = Console.ReadLine().Trim();
Port = !string.IsNullOrEmpty(readPort) ? Int32.Parse(readPort) : 21;
Console.WriteLine("What's the name of the machine you're testing? (Will be used in report name)");
MachineName = Console.ReadLine().Trim();
FullLogName = $@"{logReportPath}{MachineName}{logReportTime}";
Console.WriteLine("Enter the active program path for that machine:");
programPath = Console.ReadLine().Trim();


//// Server variables
TcpListener _listener; // The main TCP Listener
int DefinedIpAddr = 21; // Allows us to use any port if we want
DefinedIpAddr = Port;

void Start()
{ 
    _listener = new TcpListener(IPAddress.Any, DefinedIpAddr); // We start an async method that will handle the calls coming in.
    _listener.Start();
    _listener.BeginAcceptTcpClient(HandleAcceptTcpClient, _listener); // non-blocking
}


void HandleAcceptTcpClient(IAsyncResult result)
{
    TcpClient client = _listener.EndAcceptTcpClient(result);
    _listener.BeginAcceptTcpClient(HandleAcceptTcpClient, _listener);

    LogUtils mainLogs = new LogUtils();

    LogInfo logInfo = new LogInfo
    {
        LogName = FullLogName,
        Programs = programPath
    };

    mainLogs.Init(logInfo);
    ClientConnection connection = new ClientConnection(client, mainLogs);


    // This creates a new thread for each connection that comes in.
    ThreadPool.QueueUserWorkItem(connection.HandleClient, client);
}

void Stop()
{
    if (_listener != null)
    {
        _listener.Stop();
    }
}


//// Server is running
Start();
Console.WriteLine($"Listening on port: {Port}");
Console.WriteLine("Waiting on connection...");
Console.WriteLine();

for (; ; ) await Task.Delay(500000);
