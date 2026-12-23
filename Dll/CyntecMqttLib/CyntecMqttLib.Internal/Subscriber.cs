using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CyntecMqttLib.Services;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;

namespace CyntecMqttLib.Internal;

internal class Subscriber
{
	private readonly MqttConnection _conn;

	private readonly Dictionary<string, List<Action<string, string>>> _handlers = new Dictionary<string, List<Action<string, string>>>();

	private bool _handlerRegistered = false;

	private readonly object _lock = new object();

	private readonly SemaphoreSlim _brokerSyncLock = new SemaphoreSlim(1, 1);

	// 供單元測試注入模擬已連線 Broker 行為（正式環境為 null，直接走 _conn.Client）
	internal Func<bool> IsConnectedOverride { get; set; }
	internal Func<string, Task> BrokerSubscribeOverride { get; set; }
	internal Func<string, Task> BrokerUnsubscribeOverride { get; set; }

	public Subscriber(MqttConnection conn)
	{
		_conn = conn;
		_conn.Connected += async () => await ResubscribeAllAsync();
	}

	private bool IsBrokerConnected() => IsConnectedOverride?.Invoke() ?? _conn.IsConnected;

	private Task SendBrokerSubscribeAsync(string topic)
	{
		if (BrokerSubscribeOverride != null)
		{
			return BrokerSubscribeOverride(topic);
		}
		return _conn.Client.SubscribeAsync(new TopicFilterBuilder()
			.WithTopic(topic)
			.WithAtLeastOnceQoS()
			.Build());
	}

	private Task SendBrokerUnsubscribeAsync(string topic)
	{
		if (BrokerUnsubscribeOverride != null)
		{
			return BrokerUnsubscribeOverride(topic);
		}
		return _conn.Client.UnsubscribeAsync(topic);
	}

	public async Task SubscribeAsync(string topic, Action<string, string> handler)
	{
		if (string.IsNullOrEmpty(topic) || handler == null)
		{
			return;
		}
		EnsureHandlerRegistered();
		lock (_lock)
		{
			if (!_handlers.TryGetValue(topic, out var list))
			{
				list = new List<Action<string, string>>();
				_handlers[topic] = list;
			}
			if (!list.Contains(handler))
			{
				list.Add(handler);
			}
		}

		await _brokerSyncLock.WaitAsync();
		try
		{
			bool hasSubscribers;
			lock (_lock)
			{
				hasSubscribers = _handlers.ContainsKey(topic);
			}

			if (hasSubscribers && IsBrokerConnected())
			{
				try
				{
					await SendBrokerSubscribeAsync(topic);
				}
				catch { }
			}
		}
		finally
		{
			_brokerSyncLock.Release();
		}
	}

	public async Task UnsubscribeAsync(string topic, Action<string, string> handler)
	{
		if (string.IsNullOrEmpty(topic) || handler == null)
		{
			return;
		}

		bool shouldUnsubscribeBroker = false;
		lock (_lock)
		{
			if (_handlers.TryGetValue(topic, out var list))
			{
				list.Remove(handler);
				if (list.Count == 0)
				{
					_handlers.Remove(topic);
					shouldUnsubscribeBroker = true;
				}
			}
		}

		if (!shouldUnsubscribeBroker)
		{
			return;
		}

		await _brokerSyncLock.WaitAsync();
		try
		{
			bool stillEmpty;
			lock (_lock)
			{
				stillEmpty = !_handlers.ContainsKey(topic);
			}

			if (stillEmpty && IsBrokerConnected())
			{
				try
				{
					await SendBrokerUnsubscribeAsync(topic);
				}
				catch { }
			}
		}
		finally
		{
			_brokerSyncLock.Release();
		}
	}

	private async Task ResubscribeAllAsync()
	{
		EnsureHandlerRegistered();
		await _brokerSyncLock.WaitAsync();
		try
		{
			List<string> topics;
			lock (_lock)
			{
				topics = new List<string>(_handlers.Keys);
			}

			foreach (var topic in topics)
			{
				bool hasSubscribers;
				lock (_lock)
				{
					hasSubscribers = _handlers.ContainsKey(topic);
				}

				if (!hasSubscribers)
				{
					continue;
				}

				try
				{
					if (IsBrokerConnected())
					{
						await SendBrokerSubscribeAsync(topic);
					}
				}
				catch { }
			}
		}
		finally
		{
			_brokerSyncLock.Release();
		}
	}

	private void EnsureHandlerRegistered()
	{
		if (_handlerRegistered)
		{
			return;
		}
		lock (_lock)
		{
			if (_handlerRegistered)
			{
				return;
			}
			MqttClientExtensions.UseApplicationMessageReceivedHandler(_conn.Client, (Action<MqttApplicationMessageReceivedEventArgs>)delegate(MqttApplicationMessageReceivedEventArgs e)
			{
				string topic = e.ApplicationMessage.Topic;
				byte[] payload = e.ApplicationMessage.Payload;
				string arg = ((payload != null) ? Encoding.UTF8.GetString(payload) : string.Empty);
				List<Action<string, string>> list;
				lock (_lock)
				{
					list = new List<Action<string, string>>();
					foreach (KeyValuePair<string, List<Action<string, string>>> current in _handlers)
					{
						if (MqttTopicMatcher.IsMatch(topic, current.Key))
						{
							list.AddRange(current.Value.ToArray());
						}
					}
				}
				foreach (Action<string, string> current2 in list)
				{
					try
					{
						current2(topic, arg);
					}
					catch
					{
					}
				}
			});
			_handlerRegistered = true;
		}
	}
}
