using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using ExFtpServer.Utils;

namespace ExFtpServer
{
    public enum DataConnectionType
    {
        Passive,
        Active,
    }
    internal class ClientConnection
    {
        internal TcpClient _controlClient;
        internal NetworkStream _controlStream;
        internal StreamReader _controlReader;
        internal StreamWriter _controlWriter;

        internal static X509Certificate _cert = null;
        internal static SslStream _sslStream;

        internal static DataConnectionType _dataConnectionType = DataConnectionType.Active;
        internal static TcpClient _dataClient;
        internal static IPEndPoint _dataEndpoint;
        internal static TcpListener _passiveListener;
        internal static StreamReader _dataReader;
        internal static StreamWriter _dataWriter;

        internal static string _username;
        internal static string _root = @"C:\ProgramData\Excellerant\TempReportData";
        internal static string _currentDirectory = @"C:\ProgramData\Excellerant\TempReportData";
        internal static string _transferType;

        LogUtils _MainLog;

        internal void ControlClientWrite(string text)
        {
            _controlWriter.WriteLine(text);
            _controlWriter.Flush();
        }
        internal void DataClientWrite(string text)
        {
            _dataWriter.WriteLine(text);
            _dataWriter.Flush();
        }

        internal ClientConnection(TcpClient client, LogUtils MainLog)
        {
            _controlClient = client;
            _controlStream = client.GetStream();
            _controlWriter = new StreamWriter(_controlStream);
            _controlReader = new StreamReader(_controlStream);
            _MainLog = MainLog;
            if (!string.IsNullOrEmpty(MainLog.LogInfoData.Programs))
            {
                _root = MainLog.LogInfoData.Programs;
                _currentDirectory = MainLog.LogInfoData.Programs;
            }
        }


        // Handle Client =========================================================================================
        public void HandleClient(object obj)
        {
            ControlClientWrite("220 Service Ready");
            string line;

            try
            {    
                while (!string.IsNullOrEmpty(line = _controlReader.ReadLine())) // Waits for the client to send a command
                {
                    _MainLog.Write(line);
                    string response = null;
                    string[] command = line.Split(' ');
                    string cmd = command[0].ToUpperInvariant();
                    string arguments = command.Length > 1 ? line.Substring(command[0].Length + 1) : "";

                    Console.WriteLine($"Command read: {cmd}");
                    Console.WriteLine($"Arguments: {arguments}");

                    if (response == null)
                    {
                        HandleCommand(cmd, arguments, out response);
                    }

                    if (_controlClient == null)
                    {
                        break;
                    }
                    else
                    {
                        _MainLog.Write($"{response}\n");
                        Console.WriteLine($"Response: {response}");
                        Console.WriteLine("============================");

                        ControlClientWrite(response);

                        if (response.StartsWith("221"))
                        {
                            break;
                        }

                        if (cmd == "AUTH")
                        {
                            _cert = new X509Certificate(@"ExFtpServer.pfx", "warlockX51");
                            _sslStream = new SslStream(_controlStream);
                            _sslStream.AuthenticateAsServer(_cert);

                            StreamWriter tempWriter = new StreamWriter(_sslStream);
                            StreamReader tempReader = new StreamReader(_sslStream);
                            _controlWriter = tempWriter;
                            _controlReader = tempReader;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                _MainLog.Write(ex.ToString());
                throw; // ?
            }
        }


        // Handle Switching =========================================================================
        void HandleCommand(string cmd, string arguments, out string response)
        {
            switch (cmd)
            {
                case "AUTH":
                    response = AUTH(arguments);
                    break;
                case "USER":
                    response = USER(arguments);
                    break;
                case "PASS":
                    response = PASS(arguments);
                    break;
                case "CWD":
                    response = CWD(arguments);
                    break;
                case "CDUP":
                    response = CWD("..");
                    break;
                case "PWD":
                    response = PWD(arguments);
                    break;
                case "QUIT":
                    response = QUIT();
                    break;
                case "TYPE":
                    string[] splitArgs = arguments.Split(' ');
                    response = TYPE(splitArgs[0], splitArgs.Length > 1 ? splitArgs[1] : null);
                    break;
                case "PORT":
                    response = PORT(arguments);
                    break;
                case "PASV":
                    response = PASV();
                    break;
                case "LIST":
                    response = LIST(arguments, _currentDirectory);
                    break;
                case "RETR":
                    response = RETR(arguments);
                    break;
                case "STOR":
                    response = STOR(arguments);
                    break;
                case "DELE":
                    response = DELE(arguments);
                    break;

                default:
                    response = "502 Command not implemented";
                    break;
            }
        }



        // Util Functions ========================================================================
        internal static readonly Regex _invalidPathChars = new Regex(string.Join("|", Path.GetInvalidPathChars().Select(c => string.Format(CultureInfo.InvariantCulture, "\\u{0:X4}", (int)c))), RegexOptions.Compiled);

        internal static bool IsPathValid(string root, string path)
        {
            return path.StartsWith(root, StringComparison.OrdinalIgnoreCase);
        }

        internal static string NormalizeFilename(string root, string currentDir, string path)
        {
            if (path == null)
            {
                path = string.Empty;
            }

            if (_invalidPathChars.IsMatch(path))
            {
                return null;
            }

            if (path == "/")
            {
                return root;
            }
            else if (path.StartsWith("/", StringComparison.OrdinalIgnoreCase))
            {
                path = new FileInfo(Path.Combine(root, path.Substring(1))).FullName;
            }
            else
            {
                path = new FileInfo(Path.Combine(currentDir, path)).FullName;
            }

            return IsPathValid(root, path) ? path : null;
        }
        internal static long CopyStream(Stream input, Stream output, int bufferSize)
        {
            byte[] buffer = new byte[bufferSize];
            int count = 0;
            long total = 0;

            while ((count = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, count);
                total += count;
            }

            return total;
        }

        internal static long CopyStreamAscii(Stream input, Stream output, int bufferSize)
        {
            char[] buffer = new char[bufferSize];
            int count = 0;
            long total = 0;

            using (StreamReader rdr = new StreamReader(input))
            {
                using (StreamWriter wtr = new StreamWriter(output, Encoding.ASCII))
                {
                    while ((count = rdr.Read(buffer, 0, buffer.Length)) > 0)
                    {
                        wtr.Write(buffer, 0, count);
                        total += count;
                    }
                }
            }

            return total;
        }

        internal static long CopyStream(string transferType, Stream input, Stream output)
        {
            // As you can see, we copy the file differently depending on how the transfer should take place.
            // We only support ASCII and Image at this point. 
            if (transferType == "I")
            {
                return CopyStream(input, output, 4096);
            }
            else
            {
                return CopyStreamAscii(input, output, 4096);
            }
        }


        // Switch Functions ======================================================================
        string AUTH (string authMode)
        {
            if (authMode == "TLS")
            {
                return "234 Enabling TLS Connection";
            }
            else
            {
                return "504 Unrecognized AUTH mode";
            }
        }
        string USER(string username)
        {
            _username = username;
            return "331 Username OK. Enter Password:";
        }
        string PASS(string password)
        {
            if (true)
            {
                return "230 User Logged In";
            }
            else
            {
                return "530 Not Logged In";
            }
        }
        string CWD(string pathname)
        {
            return "250 Changed to new directory";
        }
        string PWD(string args)
        {
            return "257 \"/\" is current directory.";
        }
        string QUIT()
        {
            return "221 Service closing control connection";
        }
        string TYPE(string typeCode, string formatControl)
        {
            // In Section 5.3.1, the TYPE command is declared as TYPE <SP> <type-code> <CRLF>.
            // Section 4.1.2 defines the Transfer Parameter Commands, including the TYPE command
            string response = "";

            switch (typeCode)
            {
                case "A":
                case "I":
                    _transferType = typeCode;
                    response = "200 OK";
                    break;
                case "E":
                case "L":
                default:
                    response = "504 Command not implemented for that parameter.";
                    break;
            }

            if (formatControl != null)
            {
                switch (formatControl)
                {
                    case "N":
                        response = "200 OK";
                        break;
                    case "T":
                    case "C":
                    default:
                        response = "504 Command not implemented for that parameter.";
                        break;
                }
            }

            return response;
        }
        string PORT(string args)
        {
            // The port command take in a comma separated list of numbers. Each of these numbers represents a byte. 
            // An IP is address consists of 4 bytes. The port is a 16bit integer.

            // First thing is we convert both of these into a byte array
            string[] incomingArg = args.Split(',');
            byte[] incomingIp = incomingArg.Take(4).Select(s => Convert.ToByte(s, CultureInfo.InvariantCulture)).ToArray();
            byte[] incomingPort = incomingArg.Skip(4).Select(s => Convert.ToByte(s, CultureInfo.InvariantCulture)).ToArray();
            // Trying to parse port myself since above not working.
            var manualPortArr = incomingArg.Skip(4).Select(s => Int16.Parse(s)).ToArray();
            int manualPort = (manualPortArr[0] * 256) + manualPortArr[1];

            if (BitConverter.IsLittleEndian)
                Array.Reverse(incomingPort);


            //_dataEndpoint = new IPEndPoint(new IPAddress(incomingIp), BitConverter.ToInt16(incomingPort, 0));
            _dataEndpoint = new IPEndPoint(new IPAddress(incomingIp), manualPort);

            return $"200 Endpoint received";
        }
        string PASV()
        {

            // The server has to respond with the endpoint we should use to communicate.
            _dataConnectionType = DataConnectionType.Passive;

            IPAddress localAddress = ((IPEndPoint)_controlClient.Client.LocalEndPoint).Address;

            _passiveListener = new TcpListener(localAddress, 0);
            _passiveListener.Start();

            IPEndPoint localEndpoint = ((IPEndPoint)_passiveListener.LocalEndpoint);

            byte[] address = localEndpoint.Address.GetAddressBytes();
            short port = (short)localEndpoint.Port;

            byte[] portArray = BitConverter.GetBytes(port);

            if (BitConverter.IsLittleEndian)
                Array.Reverse(portArray);

            return string.Format("227 Entering Passive Mode ({0},{1},{2},{3},{4},{5})",
                          address[0], address[1], address[2], address[3], portArray[0], portArray[1]);
        }
        string LIST(string pathname, string currentDirectory)
        {
            // This is the first command that uses the data port we created.
            if (pathname == null)
            {
                pathname = string.Empty;
            }

            pathname = new DirectoryInfo(Path.Combine(currentDirectory, pathname)).FullName;

            if (IsPathValid(_root, pathname))
            {
                // Checking what type of connection we have. Be ready to connect directly or listen for a connection.
                // Both of these routes are async, so the main thread will return the 150.
                // Will run our callback when a connection is established.
                if (_dataConnectionType == DataConnectionType.Active)
                {
                    _dataClient = new TcpClient();
                    _dataClient.BeginConnect(_dataEndpoint.Address, _dataEndpoint.Port, DoList, pathname);
                }
                else
                {
                    _passiveListener.BeginAcceptTcpClient(DoList, pathname);
                }

                return string.Format("150 Opening {0} mode data transfer for LIST", _dataConnectionType);
            }

            return "450 Requested file action not taken";
        }
        void DoList(IAsyncResult result)
        {
            // We start by ending the connection. We do it differently depending on the connection type.
            // The List command specifies to use ASCII or EBCDIC
            if (_dataConnectionType == DataConnectionType.Active)
            {
                _dataClient.EndConnect(result);
            }
            else
            {
                _dataClient = _passiveListener.EndAcceptTcpClient(result);
            }

            string pathname = (string)result.AsyncState;

            using (NetworkStream dataStream = _dataClient.GetStream())
            {
                _dataReader = new StreamReader(dataStream, Encoding.ASCII);
                _dataWriter = new StreamWriter(dataStream, Encoding.ASCII);

                // The specification does not dictate the format of the data, but is good to use what a UNIX system would output for ls -l
                // Since there is no specific formatting, we may need to adjust this for different clients
                IEnumerable<string> directories = Directory.EnumerateDirectories(pathname);

                foreach (string dir in directories)
                {
                    DirectoryInfo d = new DirectoryInfo(dir);

                    string date = d.LastWriteTime < DateTime.Now - TimeSpan.FromDays(180) ?
                        d.LastWriteTime.ToString("MMM dd  yyyy") :
                        d.LastWriteTime.ToString("MMM dd HH:mm");

                    string line = string.Format("drwxr-xr-x    2 2003     2003     {0,8} {1} {2}", "4096", date, d.Name);

                    DataClientWrite(line);
                }

                IEnumerable<string> files = Directory.EnumerateFiles(pathname);

                foreach (string file in files)
                {
                    FileInfo f = new FileInfo(file);

                    string date = f.LastWriteTime < DateTime.Now - TimeSpan.FromDays(180) ?
                        f.LastWriteTime.ToString("MMM dd  yyyy") :
                        f.LastWriteTime.ToString("MMM dd HH:mm");

                    string line = string.Format("-rw-r--r--    2 2003     2003     {0,8} {1} {2}", f.Length, date, f.Name);

                    DataClientWrite(line);
                }

                _dataClient.Close();
                _dataClient = null;

                ControlClientWrite("226 Transfer complete");
            }
        }
        string RETR(string pathname)
        {
            try
            {
                pathname = NormalizeFilename(_root, _currentDirectory, pathname);

                if (IsPathValid(_root, pathname))
                {
                    if (File.Exists(pathname))
                    {
                        if (_dataConnectionType == DataConnectionType.Active)
                        {
                            _dataClient = new TcpClient();
                            _dataClient.BeginConnect(_dataEndpoint.Address, _dataEndpoint.Port, DoRetrieve, pathname);
                        }
                        else
                        {
                            _passiveListener.BeginAcceptTcpClient(DoRetrieve, pathname);
                        }

                        return string.Format("150 Opening {0} mode data transfer for RETR", _dataConnectionType);
                    }
                }
                return "550 File Not Found";
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return "500 General Error";
            }
        }
        void DoRetrieve(IAsyncResult result)
        {
            if (_dataConnectionType == DataConnectionType.Active)
            {
                _dataClient.EndConnect(result);
            }
            else
            {
                _dataClient = _passiveListener.EndAcceptTcpClient(result);
            }

            string pathname = (string)result.AsyncState;

            using (NetworkStream dataStream = _dataClient.GetStream())
            {
                using (FileStream fs = new FileStream(pathname, FileMode.Open, FileAccess.Read))
                {
                    CopyStream(_transferType, fs, dataStream);
                }
            }
            _dataClient.Close();
            _dataClient = null;

            ControlClientWrite("226 Closing data connection, file transfer successful");
        }
        string STOR(string pathname)
        {
            try
            {
                pathname = NormalizeFilename(_root, _currentDirectory, pathname);
                if (_dataConnectionType == DataConnectionType.Active)
                {
                    _dataClient = new TcpClient();
                    _dataClient.BeginConnect(_dataEndpoint.Address, _dataEndpoint.Port, DoStore, pathname);
                }
                else
                {
                    _passiveListener.BeginAcceptTcpClient(DoStore, pathname);
                }
                return string.Format("150 Opening {0} mode data transfer for STOR", _dataConnectionType);
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return "550 File Not Found";
            }
        }
        void DoStore(IAsyncResult result)
        {
            if (_dataConnectionType == DataConnectionType.Active)
            {
                _dataClient.EndConnect(result);
            }
            else
            {
                _dataClient = _passiveListener.EndAcceptTcpClient(result);
            }

            string pathname = (string)result.AsyncState;

            using (NetworkStream? dataStream = _dataClient.GetStream())
            {
                using (FileStream fs = new FileStream(pathname, FileMode.OpenOrCreate, FileAccess.Write))
                {
                    CopyStream(_transferType, dataStream, fs);
                }
            }
            _dataClient.Close();
            _dataClient = null;

            ControlClientWrite("226 Closing data connection, file transfer successful");
        }
        string DELE(string pathname)
        {
            try
            {
                pathname = NormalizeFilename(_root, _currentDirectory, pathname);

                if (IsPathValid(_root, pathname))
                {
                    if (File.Exists(pathname))
                    {
                        File.Delete(pathname);

                        ControlClientWrite("250 Delete File Complete");

                        return "250 Delete File Complete";
                    }
                }
                ControlClientWrite("550 Error: File not found");
                return "550 Error: File Not Found";

            }
            catch (Exception ex)
            {
                Console.WriteLine(ex.ToString());
                return "500 Error: General Delete Error";
            }
        }
    }
}
