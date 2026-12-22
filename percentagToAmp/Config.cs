using Newtonsoft.Json;
using NLog.Config;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static percentagToAmp.Utility;

namespace percentagToAmp
{
    public static class Config
    {
        // 上位 MES / MQTT 連線
        public static string IpAddress { get; private set; } = string.Empty;
        public static int Port { get; private set; } = 0;
        public static string Factory { get; set; } = string.Empty;
        public static string Floor { get; set; } = string.Empty;
        public static string Area { get; set; } = string.Empty;
        public static string EqpNo { get; set; } = string.Empty;
        public static string AccessDBPath { get; private set; } = string.Empty;

        // PLC 連線
        public static string PlcIpAddress { get; private set; } = "192.168.1.2";
        public static int PlcPort { get; private set; } = 5000;

        // 是否啟用 EAP 模擬測試分頁 (預設關閉以防現場誤觸)
        public static bool EnableSimulation { get; private set; } = false;

        // 警報過濾清單 (屬於 Warning 的代碼不上報 AlarmReport 且不切換為 ALARM 狀態)
        public static HashSet<string> WarningList { get; private set; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public static Dictionary<VID, List<string>> Svid_Info { get; private set; } = new Dictionary<VID, List<string>>();

        public static void LoadConfig(string configPath)
        {
            if (!File.Exists(configPath))
                return;

            string json = File.ReadAllText(configPath);
            var config = JsonConvert.DeserializeObject<ConfigRoot>(json);

            if (config == null)
                return;

            // 上位連線 (MES / MQTT)
            if (config.Connection != null)
            {
                IpAddress = config.Connection.IpAddress;
                Port = config.Connection.Port;
                Factory = config.Connection.Factory;
                Floor = config.Connection.Floor;
                Area = config.Connection.Area;
                EqpNo = config.Connection.EqpNo;
                AccessDBPath = config.Connection.AccessDBPath;
            }

            // PLC 連線
            if (config.PlcConnection != null)
            {
                if (!string.IsNullOrWhiteSpace(config.PlcConnection.IpAddress))
                    PlcIpAddress = config.PlcConnection.IpAddress;
                if (config.PlcConnection.Port > 0)
                    PlcPort = config.PlcConnection.Port;
            }

            // 模擬測試分頁顯示開關
            EnableSimulation = config.EnableSimulation;

            // 載入 Warning 過濾清單
            WarningList.Clear();
            if (config.WarningList != null)
            {
                foreach (var code in config.WarningList)
                {
                    if (!string.IsNullOrWhiteSpace(code))
                        WarningList.Add(code.Trim());
                }
            }

            Svid_Info.Clear();
            if (config.SvidMappings != null)
            {
                foreach (var map in config.SvidMappings)
                {
                    if (Enum.IsDefined(typeof(VID), map.Vid))
                    {
                        VID vid = (VID)map.Vid;
                        Svid_Info[vid] = map.Controls;
                    }
                }
            }
        }
    }

    public class ConnectionConfig
    {
        public string IpAddress { get; set; } = string.Empty;
        public int Port { get; set; } = 0;
        public string Factory { get; set; } = string.Empty;
        public string Floor { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string EqpNo { get; set; } = string.Empty;
        public string AccessDBPath { get; set; } = string.Empty;
    }

    public class PlcConnectionConfig
    {
        public string IpAddress { get; set; } = "192.168.1.2";
        public int Port { get; set; } = 5000;
    }

    public class SvidMapping
    {
        public int Vid { get; set; }
        public List<string> Controls { get; set; }
    }

    public class ConfigRoot
    {
        public bool EnableSimulation { get; set; } = false;
        public ConnectionConfig Connection { get; set; }
        public PlcConnectionConfig PlcConnection { get; set; }
        public List<string> WarningList { get; set; } = new List<string>();
        public List<SvidMapping> SvidMappings { get; set; }
    }
}
