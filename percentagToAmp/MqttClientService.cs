using System;
using System.Collections.Concurrent;
using System.Threading;
using System.Threading.Tasks;
using System.Timers;
using CyntecMqttLib.Interfaces;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;

namespace CyntecMqttClient
{
    /// <summary>
    /// 基於 <see cref="MqttBus"/> (CyntecMqttLib) 的機台端 MQTT 協定適配層。
    /// 所有發送訊息皆經由 <see cref="MqttBus.PublishAsync{T}"/> 自動封裝標準 MessageEnvelope（含 MessageId、TimestampUtc、Payload）。
    /// </summary>
    public class MqttClientService : IDisposable
    {
        private readonly string _eqpNo;
        private readonly MqttBus _bus;
        private readonly System.Timers.Timer _heartbeatTimer;
        private readonly object _heartbeatLock = new object();
        private readonly ConcurrentDictionary<string, DateTime> _processedMessageIds = new(StringComparer.Ordinal);
        private static readonly TimeSpan MessageDedupWindow = TimeSpan.FromMinutes(5);

        private int _disposed = 0;
        private int _isSubscribed = 0;
        private long _lastIamHereUtcTicks = 0;

        private bool IsDisposed => Volatile.Read(ref _disposed) != 0;

        public string ReportTopic { get; }
        public string CommandTopic { get; }
        public int MesAliveTimeoutSeconds { get; set; } = 90;
        public LogLevel LogLevel { get; set; } = LogLevel.Info;

        public bool IsConnected => !IsDisposed && _bus.IsConnected;

        public bool IsMesAlive
        {
            get
            {
                long lastTicks = Interlocked.Read(ref _lastIamHereUtcTicks);
                if (!IsConnected || lastTicks <= 0)
                {
                    return false;
                }

                return (DateTime.UtcNow - new DateTime(lastTicks, DateTimeKind.Utc)).TotalSeconds <= MesAliveTimeoutSeconds;
            }
        }

        public event EventHandler? Connected;
        public event EventHandler? Disconnected;
        public event EventHandler<MqttCommandEventArgs>? CommandReceived;
        public event EventHandler<MqttReplyEventArgs>? ReplyReceived;
        public event EventHandler<MqttMessageErrorEventArgs>? MessageError;
        public event Func<MqttCommandPayload, Task>? TimeCalibrateReceived;
        public event Func<MqttCommandPayload, Task>? StatusReqReceived;
        public event Func<MqttCommandPayload, Task>? TerminalDisplayReceived;

        public MqttClientService(string host, int port, string factory, string floor, string area, string eqpNo)
        {
            _eqpNo = eqpNo ?? string.Empty;
            string prefix = $"{factory}/{floor}/{area}/{_eqpNo}";
            ReportTopic = $"{prefix}/Report";
            CommandTopic = $"{prefix}/Command";

            string clientId = $"EQ_{_eqpNo}_{Guid.NewGuid():N}";
            _bus = new MqttBus(host, port, clientId);
            _bus.Connected += OnBusConnected;
            _bus.Disconnected += OnBusDisconnected;

            // 依通訊協定規範 2.7 節：每 30 秒主動發送一次 AreYouThere 存活檢測
            _heartbeatTimer = new System.Timers.Timer(30000);
            _heartbeatTimer.AutoReset = true;
            _heartbeatTimer.Elapsed += HeartbeatTimer_Elapsed;
        }

        public async Task ConnectAsync()
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(nameof(MqttClientService));
            }

            if (Interlocked.CompareExchange(ref _isSubscribed, 1, 0) == 0)
            {
                await _bus.SubscribeAsync(CommandTopic, OnCommandTopicMessage);
            }

            await _bus.ConnectAsync();

            EnsureHeartbeatTimerStarted();
        }

        public async Task DisconnectAsync()
        {
            StopHeartbeatTimer();
            Interlocked.Exchange(ref _lastIamHereUtcTicks, 0);

            if (Interlocked.Exchange(ref _isSubscribed, 0) == 1)
            {
                try
                {
                    await _bus.UnsubscribeAsync(CommandTopic, OnCommandTopicMessage);
                }
                catch
                {
                    // 忽略斷線退訂異常
                }
            }

            await _bus.DisconnectAsync();
        }

        /// <summary>
        /// 發送上報訊息（經 MqttBus.PublishAsync 自動封裝標準 MessageEnvelope 並帶入 MessageId）。
        /// </summary>
        public Task PublishReportAsync(object payload)
        {
            if (IsDisposed)
            {
                throw new ObjectDisposedException(nameof(MqttClientService));
            }

            if (payload == null)
            {
                throw new ArgumentNullException(nameof(payload));
            }

            return _bus.PublishAsync(ReportTopic, payload);
        }

        public Task PublishRemoteCommandReplyAsync(string transactionId, string remoteCMDType, string result, string message, string? machine = null)
        {
            var reply = new ReplyRemoteCommand
            {
                TransactionID = transactionId ?? string.Empty,
                CMD = MqttCommands.ReplyRemoteCMD,
                DATE = DateTime.Now.ToString("yyyyMMddHHmmss"),
                Machine = string.IsNullOrWhiteSpace(machine) ? _eqpNo : machine,
                RemoteCMDType = remoteCMDType ?? string.Empty,
                RtnResult = result ?? string.Empty,
                RtnMsg = message ?? string.Empty
            };

            return PublishReportAsync(reply);
        }

        public Task PublishTimeCalibrateReplyAsync(string transactionId, string result, string message, string? machine = null)
        {
            var reply = new ReplyTimeCalibrate
            {
                TransactionID = transactionId ?? string.Empty,
                CMD = MqttCommands.ReplyTimeCalibrate,
                DATE = DateTime.Now.ToString("yyyyMMddHHmmss"),
                Machine = string.IsNullOrWhiteSpace(machine) ? _eqpNo : machine,
                RtnResult = result ?? string.Empty,
                RtnMsg = message ?? string.Empty
            };

            return PublishReportAsync(reply);
        }

        public Task PublishStatusReqReplyAsync(string transactionId, string result, string message, string currentStatus, string alarmCode, string? machine = null)
        {
            var reply = new ReplyStatusRequest
            {
                TransactionID = transactionId ?? string.Empty,
                CMD = MqttCommands.ReplyStatusReq,
                DATE = DateTime.Now.ToString("yyyyMMddHHmmss"),
                Machine = string.IsNullOrWhiteSpace(machine) ? _eqpNo : machine,
                CurrentStatus = currentStatus ?? string.Empty,
                AlarmCode = alarmCode ?? "0",
                RtnResult = result ?? string.Empty,
                RtnMsg = message ?? string.Empty
            };

            return PublishReportAsync(reply);
        }

        public Task PublishTerminalDisplayReplyAsync(string transactionId, string result, string message, string? machine = null)
        {
            var reply = new ReplyTerminalDisplay
            {
                TransactionID = transactionId ?? string.Empty,
                CMD = MqttCommands.ReplyTerminalDisplay,
                DATE = DateTime.Now.ToString("yyyyMMddHHmmss"),
                Machine = string.IsNullOrWhiteSpace(machine) ? _eqpNo : machine,
                RtnResult = result ?? string.Empty,
                RtnMsg = message ?? string.Empty
            };

            return PublishReportAsync(reply);
        }

        private void EnsureHeartbeatTimerStarted()
        {
            lock (_heartbeatLock)
            {
                if (!IsDisposed && !_heartbeatTimer.Enabled)
                {
                    _heartbeatTimer.Start();
                }
            }
        }

        private void StopHeartbeatTimer()
        {
            lock (_heartbeatLock)
            {
                if (!IsDisposed)
                {
                    _heartbeatTimer.Stop();
                }
            }
        }

        private void OnBusConnected()
        {
            if (IsDisposed)
            {
                return;
            }

            // 確保首次連線或背景自動重連成功後皆會啟動心跳計時器，並立即發送一次心跳
            EnsureHeartbeatTimerStarted();
            Connected?.Invoke(this, EventArgs.Empty);
            _ = SendAreYouThereAsync();
        }

        private void OnBusDisconnected()
        {
            Interlocked.Exchange(ref _lastIamHereUtcTicks, 0);
            if (IsDisposed)
            {
                return;
            }

            Disconnected?.Invoke(this, EventArgs.Empty);
        }

        private void HeartbeatTimer_Elapsed(object? sender, ElapsedEventArgs e)
        {
            if (IsDisposed || !IsConnected)
            {
                return;
            }

            _ = SendAreYouThereAsync();
        }

        private async Task SendAreYouThereAsync()
        {
            if (IsDisposed || !IsConnected)
            {
                return;
            }

            try
            {
                var req = new AreYouThereRequest
                {
                    TransactionID = Guid.NewGuid().ToString(),
                    CMD = MqttCommands.AreYouThere,
                    DATE = DateTime.Now.ToString("yyyyMMddHHmmss"),
                    Machine = _eqpNo
                };

                await PublishReportAsync(req);
            }
            catch
            {
                // 心跳發送失敗由下次定時重試與 IsMesAlive 逾時判定處理
            }
        }

        private void OnCommandTopicMessage(string topic, string rawJson)
        {
            if (IsDisposed || string.IsNullOrWhiteSpace(rawJson))
            {
                return;
            }

            // 移至背景執行緒解析與派發，避免阻塞底層 Subscriber 接收迴圈
            _ = Task.Run(() => ProcessIncomingMessageAsync(topic, rawJson));
        }

        private async Task ProcessIncomingMessageAsync(string topic, string rawJson)
        {
            try
            {
                JObject root = JObject.Parse(rawJson);

                string? messageId = root.Value<string>("MessageId");
                string? timestampUtc = root.Value<string>("TimestampUtc");
                JToken? payloadToken = root["Payload"];

                // 相容標準 MessageEnvelope 信封格式與無信封平層格式
                MqttCommandPayload? payload = payloadToken != null && payloadToken.Type == JTokenType.Object
                    ? payloadToken.ToObject<MqttCommandPayload>()
                    : root.ToObject<MqttCommandPayload>();

                if (payload == null || string.IsNullOrWhiteSpace(payload.CMD))
                {
                    RaiseMessageError(topic, rawJson, "Incoming MQTT message missing Payload or CMD.");
                    return;
                }

                // 若帶有 MessageId 則執行 5 分鐘去重防呆
                if (!string.IsNullOrWhiteSpace(messageId))
                {
                    DateTime now = DateTime.UtcNow;
                    foreach (var kv in _processedMessageIds)
                    {
                        if (now - kv.Value > MessageDedupWindow)
                        {
                            _processedMessageIds.TryRemove(kv.Key, out _);
                        }
                    }

                    if (!_processedMessageIds.TryAdd(messageId, now))
                    {
                        return;
                    }
                }

                string cmd = payload.CMD.Trim();
                payload.CMD = cmd;

                // 收到任何來自 EAP 的合法指令或心跳回覆皆代表 EAP 存活
                if (string.Equals(cmd, MqttCommands.IamHere, StringComparison.OrdinalIgnoreCase))
                {
                    Interlocked.Exchange(ref _lastIamHereUtcTicks, DateTime.UtcNow.Ticks);
                    RaiseReplyReceived(messageId, timestampUtc, payload);
                    return;
                }

                if (string.Equals(cmd, MqttCommands.AreYouThere, StringComparison.OrdinalIgnoreCase))
                {
                    Interlocked.Exchange(ref _lastIamHereUtcTicks, DateTime.UtcNow.Ticks);
                    var iamHere = new IamHereReply
                    {
                        TransactionID = payload.TransactionID ?? string.Empty,
                        CMD = MqttCommands.IamHere,
                        DATE = DateTime.Now.ToString("yyyyMMddHHmmss"),
                        Machine = _eqpNo,
                        RtnResult = "PASS",
                        RtnMsg = string.Empty
                    };
                    await PublishReportAsync(iamHere);
                    return;
                }

                if (string.Equals(cmd, MqttCommands.RemoteCMD, StringComparison.OrdinalIgnoreCase))
                {
                    CommandReceived?.Invoke(this, new MqttCommandEventArgs
                    {
                        TransactionID = payload.TransactionID ?? string.Empty,
                        CMD = cmd,
                        Machine = payload.Machine ?? string.Empty,
                        RemoteCMDType = payload.RemoteCMDType?.Trim() ?? string.Empty,
                        RecipeID = payload.RecipeID?.Trim() ?? string.Empty,
                        MessageId = messageId,
                        TimestampUtc = timestampUtc,
                        TypedPayload = payload
                    });
                    return;
                }

                if (string.Equals(cmd, MqttCommands.TimeCalibrate, StringComparison.OrdinalIgnoreCase))
                {
                    var handler = TimeCalibrateReceived;
                    if (handler != null)
                    {
                        await handler(payload);
                    }
                    return;
                }

                if (string.Equals(cmd, MqttCommands.StatusReq, StringComparison.OrdinalIgnoreCase))
                {
                    var handler = StatusReqReceived;
                    if (handler != null)
                    {
                        await handler(payload);
                    }
                    return;
                }

                if (string.Equals(cmd, MqttCommands.TerminalDisplay, StringComparison.OrdinalIgnoreCase))
                {
                    var handler = TerminalDisplayReceived;
                    if (handler != null)
                    {
                        await handler(payload);
                    }
                    return;
                }

                // 其餘 Reply* 訊息交由 ReplyReceived 事件處理
                RaiseReplyReceived(messageId, timestampUtc, payload);
            }
            catch (Exception ex)
            {
                RaiseMessageError(topic, rawJson, ex.Message, ex);
            }
        }

        private void RaiseReplyReceived(string? messageId, string? timestampUtc, MqttCommandPayload payload)
        {
            ReplyReceived?.Invoke(this, new MqttReplyEventArgs
            {
                Message = new MqttCommandMessage
                {
                    MessageId = messageId,
                    TimestampUtc = timestampUtc,
                    Payload = payload,
                    TypedPayload = payload
                },
                IsTimeout = false,
                ErrorMessage = null
            });
        }

        private void RaiseMessageError(string topic, string rawJson, string errorMessage, Exception? ex = null)
        {
            MessageError?.Invoke(this, new MqttMessageErrorEventArgs
            {
                Topic = topic,
                Payload = rawJson,
                ErrorMessage = errorMessage,
                Exception = ex
            });
        }

        public void Dispose()
        {
            if (Interlocked.Exchange(ref _disposed, 1) != 0)
            {
                return;
            }

            Interlocked.Exchange(ref _lastIamHereUtcTicks, 0);

            lock (_heartbeatLock)
            {
                _heartbeatTimer.Stop();
                _heartbeatTimer.Elapsed -= HeartbeatTimer_Elapsed;
                _heartbeatTimer.Dispose();
            }

            _bus.Connected -= OnBusConnected;
            _bus.Disconnected -= OnBusDisconnected;

            if (Interlocked.Exchange(ref _isSubscribed, 0) == 1)
            {
                try
                {
                    // 脫離呼叫端 SynchronizationContext 並加逾時保護，避免 UI 執行緒關閉時死鎖
                    Task.Run(() => _bus.UnsubscribeAsync(CommandTopic, OnCommandTopicMessage))
                        .Wait(TimeSpan.FromSeconds(1));
                }
                catch
                {
                    // 忽略關閉期間退訂異常
                }
            }

            _bus.Dispose();
        }
    }
}
