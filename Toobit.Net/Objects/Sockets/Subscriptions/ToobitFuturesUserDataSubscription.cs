using CryptoExchange.Net.Objects;
using CryptoExchange.Net.Objects.Sockets;
using CryptoExchange.Net.Sockets;
using CryptoExchange.Net.Sockets.Default;
using CryptoExchange.Net.Sockets.Default.Routing;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using Toobit.Net.Clients.UsdtFuturesApi;
using Toobit.Net.Objects.Models;

namespace Toobit.Net.Objects.Sockets.Subscriptions
{
    /// <inheritdoc />
    internal class ToobitFuturesUserDataSubscription: Subscription
    {
        private readonly ToobitSocketClientUsdtFuturesApi _client;

        private readonly Action<DataEvent<ToobitAccountUpdate[]>>? _accountHandler;
        private readonly Action<DataEvent<ToobitFuturesOrderUpdate[]>>? _orderHandler;
        private readonly Action<DataEvent<ToobitPositionUpdate[]>>? _positionHandler;
        private readonly Action<DataEvent<ToobitUserTradeUpdate[]>>? _userTradeHandler;

        /// <summary>
        /// ctor
        /// </summary>
        public ToobitFuturesUserDataSubscription(
            ILogger logger,
            ToobitSocketClientUsdtFuturesApi client,
            Action<DataEvent<ToobitAccountUpdate[]>>? accountHandler = null,
            Action<DataEvent<ToobitFuturesOrderUpdate[]>>? orderHandler = null,
            Action<DataEvent<ToobitPositionUpdate[]>>? positionHandler = null,
            Action<DataEvent<ToobitUserTradeUpdate[]>>? tradeHandler = null) : base(logger, false)
        {
            _client = client;
            _accountHandler = accountHandler;
            _orderHandler = orderHandler;
            _positionHandler = positionHandler;
            _userTradeHandler = tradeHandler;

            MessageRouter = MessageRouter.Create([
                MessageRoute.CreateForEvent<ToobitAccountUpdate[]>("outboundContractAccountInfo", HandleAccountInfo),
                MessageRoute.CreateForEvent<ToobitPositionUpdate[]>("outboundContractPositionInfo", HandlePositionUpdate),
                MessageRoute.CreateForEvent<ToobitFuturesOrderUpdate[]>("contractExecutionReport", HandleOrderUpdate),
                MessageRoute.CreateForEvent<ToobitUserTradeUpdate[]>("ticketInfo", HandleUserTradeUpdate),
                
                // Also register futures routes to prevent warnings for futures messages being received on the spot socket
                MessageRoute.CreateForEvent<ToobitAccountUpdate[]>("outboundAccountInfo", (_, _, _, _) => CallResult.Ok()),
                MessageRoute.CreateForEvent<ToobitOrderUpdate[]>("executionReport", (_, _, _, _) => CallResult.Ok()),
                ]);
        }

        /// <inheritdoc />
        protected override Query? GetSubQuery(SocketConnection connection) => null;

        /// <inheritdoc />
        protected override Query? GetUnsubQuery(SocketConnection connection) => null;


        public CallResult HandleAccountInfo(SocketConnection connection, DateTime receiveTime, string? originalData, ToobitAccountUpdate[] message)
        {
            DateTime? timestamp = message.Length > 0 ? message.Max(x => x.EventTime) : null;
            if (timestamp != null)
                _client.UpdateTimeOffset(timestamp.Value);

            _accountHandler?.Invoke(
                    new DataEvent<ToobitAccountUpdate[]>(ToobitExchange.ExchangeName, message, receiveTime, originalData)
                        .WithStreamId("FuturesAccount")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );
            
            return CallResult.Ok();
        }

        public CallResult HandleOrderUpdate(SocketConnection connection, DateTime receiveTime, string? originalData, ToobitFuturesOrderUpdate[] message)
        {
            DateTime? timestamp = message.Length > 0 ? message.Max(x => x.EventTime) : null;
            if (timestamp != null)
                _client.UpdateTimeOffset(timestamp.Value);

            _orderHandler?.Invoke(
                    new DataEvent<ToobitFuturesOrderUpdate[]>(ToobitExchange.ExchangeName, message, receiveTime, originalData)
                        .WithStreamId("FuturesOrder")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );
            
            return CallResult.Ok();
        }

        public CallResult HandleUserTradeUpdate(SocketConnection connection, DateTime receiveTime, string? originalData, ToobitUserTradeUpdate[] message)
        {
            // Spot symbols: ETHUSDT, BTCUSDT, etc.
            // Futures symbols: BTC-SWAP-USDT, ETH-SWAP-USDT, etc.
            var futuresTrades = message.Where(x => x.Symbol.Contains("-")).ToArray();
            if (futuresTrades.Length == 0)
                return CallResult.Ok();

            DateTime? timestamp = message.Length > 0 ? message.Max(x => x.EventTime) : null;
            if (timestamp != null)
                _client.UpdateTimeOffset(timestamp.Value);

            _userTradeHandler?.Invoke(
                    new DataEvent<ToobitUserTradeUpdate[]>(ToobitExchange.ExchangeName, futuresTrades, receiveTime, originalData)
                        .WithStreamId("UserTrade")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );

            return CallResult.Ok();
        }

        public CallResult HandlePositionUpdate(SocketConnection connection, DateTime receiveTime, string? originalData, ToobitPositionUpdate[] message)
        {
            DateTime? timestamp = message.Length > 0 ? message.Max(x => x.EventTime) : null;
            if (timestamp != null)
                _client.UpdateTimeOffset(timestamp.Value);

            _positionHandler?.Invoke(
                    new DataEvent<ToobitPositionUpdate[]>(ToobitExchange.ExchangeName, message, receiveTime, originalData)
                        .WithStreamId("FuturesPosition")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );

            return CallResult.Ok();
        }
    }
}
