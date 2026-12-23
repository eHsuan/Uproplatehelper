using System;
using System.Collections.Generic;

namespace CyntecMqttClient
{
    /// <summary>
    /// EAP 機台自動化通訊協定標準指令名稱常數。
    /// </summary>
    public static class MqttCommands
    {
        public const string EventReport = "EventReport";
        public const string ReplyEventReport = "ReplyEventReport";
        public const string TrackInReq = "TrackInReq";
        public const string ReplyTrackInReq = "ReplyTrackInReq";
        public const string TrackOutReq = "TrackOutReq";
        public const string ReplyTrackOutReq = "ReplyTrackOutReq";
        public const string AlarmReport = "AlarmReport";
        public const string ReplyAlarm = "ReplyALARM";
        public const string ProcessDataReport = "ProcessDataReport";
        public const string ReplyProcessDataReport = "ReplyProcessDataReport";
        public const string StatusChangeReport = "StatusChangeReport";
        public const string ReplyStatusChangeReport = "ReplyStatusChangeReport";
        public const string AreYouThere = "AreYouThere";
        public const string IamHere = "IamHere";
        public const string TimeCalibrate = "TimeCalibrate";
        public const string ReplyTimeCalibrate = "ReplyTimeCalibrate";
        public const string StatusReq = "StatusReq";
        public const string ReplyStatusReq = "ReplyStatusReq";
        public const string RemoteCMD = "RemoteCMD";
        public const string ReplyRemoteCMD = "ReplyRemoteCMD";
        public const string TerminalDisplay = "TerminalDisplay";
        public const string ReplyTerminalDisplay = "ReplyTerminalDisplay";
        public const string SelectParameter = "SelectParameter";
        public const string ReplySelectParameter = "ReplySelectParameter";
        public const string EditParameter = "Edit_Parameter";
        public const string ReplyEditParameter = "ReplyEditParameter";
        public const string InitTraceData = "InitTraceData";
        public const string ReplyInitTraceData = "ReplyInitTraceData";
        public const string RtnTraceData = "RtnTraceData";
        public const string ReplyRtnTraceData = "ReplyRtnTraceData";
    }

    /// <summary>
    /// 遠端控制指令類型常數（RemoteCMDType）。
    /// </summary>
    public static class MqttRemoteCommandTypes
    {
        public const string Start = "START";
        public const string Stop = "STOP";
        public const string PPSelect = "PP_SELECT";
        public const string Pause = "PAUSE";
        public const string Resume = "RESUME";
    }

    public class MqttMessageBase
    {
        public string TransactionID { get; set; } = string.Empty;
        public string CMD { get; set; } = string.Empty;
        public string DATE { get; set; } = string.Empty;
        public string Machine { get; set; } = string.Empty;
    }

    public class MqttReplyBase : MqttMessageBase
    {
        public string RtnResult { get; set; } = string.Empty;
        public string RtnMsg { get; set; } = string.Empty;
    }

    public class MqttCommandPayload : MqttMessageBase
    {
        public string RemoteCMDType { get; set; } = string.Empty;
        public string RecipeID { get; set; } = string.Empty;
        public string RtnResult { get; set; } = string.Empty;
        public string RtnMsg { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string CurrentStatus { get; set; } = string.Empty;
        public string AlarmCode { get; set; } = string.Empty;
    }

    public class MqttCommandMessage
    {
        public string? MessageId { get; set; }
        public string? TimestampUtc { get; set; }
        public MqttCommandPayload? Payload { get; set; }
        public MqttMessageBase? TypedPayload { get; set; }
    }

    public class MqttCommandEventArgs : EventArgs
    {
        public string TransactionID { get; set; } = string.Empty;
        public string CMD { get; set; } = string.Empty;
        public string Machine { get; set; } = string.Empty;
        public string RemoteCMDType { get; set; } = string.Empty;
        public string RecipeID { get; set; } = string.Empty;
        public string? MessageId { get; set; }
        public string? TimestampUtc { get; set; }
        public MqttMessageBase? TypedPayload { get; set; }
    }

    public class MqttReplyEventArgs : EventArgs
    {
        public MqttCommandMessage? Message { get; set; }
        public bool IsTimeout { get; set; }
        public string? ErrorMessage { get; set; }
    }

    public class MqttMessageErrorEventArgs : EventArgs
    {
        public string Topic { get; set; } = string.Empty;
        public string Payload { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
        public Exception? Exception { get; set; }
    }

    public class TrackInRequest : MqttMessageBase
    {
        public string MaterialID { get; set; } = string.Empty;
        public string CassetteID { get; set; } = string.Empty;
        public string WorkOrder { get; set; } = string.Empty;
        public string UserID { get; set; } = string.Empty;
        public string ToolingID { get; set; } = string.Empty;
        public string PanelID { get; set; } = string.Empty;
        public string Qty { get; set; } = string.Empty;
    }

    public class TrackOutRequest : MqttMessageBase
    {
        public string MaterialID { get; set; } = string.Empty;
        public List<string> CassetteID { get; set; } = new();
        public List<string> WorkOrder { get; set; } = new();
        public string UserID { get; set; } = string.Empty;
        public string ToolingID { get; set; } = string.Empty;
        public List<string> PanelList { get; set; } = new();
        public string Qty { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        public string NGCode { get; set; } = string.Empty;
    }

    public class AlarmReportRequest : MqttMessageBase
    {
        public string AlarmStatus { get; set; } = string.Empty;
        public string AlarmCode { get; set; } = string.Empty;
        public string AlarmMsg { get; set; } = string.Empty;
        public string AlarmType { get; set; } = string.Empty;
    }

    public class ProcessDataParameter
    {
        public string Parameter { get; set; } = string.Empty;
        public string Value { get; set; } = string.Empty;
    }

    public class ProcessDataReportRequest : MqttMessageBase
    {
        public string UserID { get; set; } = string.Empty;
        public string MaterialID { get; set; } = string.Empty;
        public string CassetteID { get; set; } = string.Empty;
        public string WorkOrder { get; set; } = string.Empty;
        public string RecipeID { get; set; } = string.Empty;
        public string Result { get; set; } = string.Empty;
        public string ProcessTime { get; set; } = string.Empty;
        public List<ProcessDataParameter> ProcessData { get; set; } = new();
    }

    public class StatusChangeReportRequest : MqttMessageBase
    {
        public string OldStatus { get; set; } = string.Empty;
        public string NewStatus { get; set; } = string.Empty;
    }

    public class AreYouThereRequest : MqttMessageBase
    {
    }

    public class IamHereReply : MqttReplyBase
    {
    }

    public class ReplyRemoteCommand : MqttReplyBase
    {
        public string RemoteCMDType { get; set; } = string.Empty;
    }

    public class ReplyTimeCalibrate : MqttReplyBase
    {
    }

    public class ReplyStatusRequest : MqttReplyBase
    {
        public string CurrentStatus { get; set; } = string.Empty;
        public string AlarmCode { get; set; } = string.Empty;
    }

    public class ReplyTerminalDisplay : MqttReplyBase
    {
    }
}
