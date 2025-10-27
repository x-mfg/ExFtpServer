using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ExFtpServer.Utils
{
    internal class LogInfo
    {
        public string? Programs;
        public string? LogName;
    }
    internal class LogUtils
    {
        // Logging Variables
        internal LogInfo LogInfoData;

        internal void Init(LogInfo logInfo)
        {
            LogInfoData = logInfo;
        }

        //internal void Bind(State SharedState)
        //{
        //    if (!string.IsNullOrWhiteSpace(LogInfoData.Programs))
        //    {
        //        SharedState.ServerRoot = LogInfoData.Programs;
        //        SharedState.ServerCurrentDirectory = LogInfoData.Programs;
        //    }
        //}

        internal void Write(string text)
        {
            try
            {
                File.AppendAllText(LogInfoData.LogName, text + "\n");
            }
            catch
            {
                // Nothing
            }
        }
    }
}
