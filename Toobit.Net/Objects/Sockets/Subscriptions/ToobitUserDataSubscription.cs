using CryptoExchange.Net.Objects;
using CryptoExchange.Net.Objects.Sockets;
using CryptoExchange.Net.Sockets;
using CryptoExchange.Net.Sockets.Default;
using CryptoExchange.Net.Sockets.Default.Routing;
using Microsoft.Extensions.Logging;
using System;
using System.Linq;
using Toobit.Net.Clients.SpotApi;
using Toobit.Net.Objects.Models;

namespace Toobit.Net.Objects.Sockets.Subscriptions
{
    /// <inheritdoc />
    internal class ToobitUserDataSubscription : Subscription
    {
        private readonly ToobitSocketClientSpotApi _client;

        private readonly Action<DataEvent<ToobitAccountUpdate>>? _accountHandler;
        private readonly Action<DataEvent<ToobitOrderUpdate[]>>? _orderHandler;
        private readonly Action<DataEvent<ToobitUserTradeUpdate[]>>? _userTradeHandler;

        /// <summary>
        /// ctor
        /// </summary>
        public ToobitUserDataSubscription(
            ILogger logger,
            ToobitSocketClientSpotApi client,
            Action<DataEvent<ToobitAccountUpdate>>? accountHandler = null,
            Action<DataEvent<ToobitOrderUpdate[]>>? orderHandler = null,
            Action<DataEvent<ToobitUserTradeUpdate[]>>? tradeHandler = null) : base(logger, false)
        {
            _client = client;

            _accountHandler = accountHandler;
            _orderHandler = orderHandler;
            _userTradeHandler = tradeHandler;

            MessageRouter = MessageRouter.Create([
                MessageRoute.CreateForEvent<ToobitAccountUpdate[]>("outboundAccountInfo", HandleAccountInfo),
                MessageRoute.CreateForEvent<ToobitOrderUpdate[]>("executionReport", HandleOrderUpdate),
                MessageRoute.CreateForEvent<ToobitUserTradeUpdate[]>("ticketInfo", HandleUserTrade),

                // Also register futures routes to prevent warnings for futures messages being received on the spot socket
                MessageRoute.CreateForEvent<ToobitAccountUpdate[]>("outboundContractAccountInfo", (_, _, _, _) => CallResult.Ok()),
                MessageRoute.CreateForEvent<ToobitPositionUpdate[]>("outboundContractPositionInfo", (_, _, _, _) => CallResult.Ok()),
                MessageRoute.CreateForEvent<ToobitFuturesOrderUpdate[]>("contractExecutionReport", (_, _, _, _) => CallResult.Ok()),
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
                    new DataEvent<ToobitAccountUpdate>(ToobitExchange.ExchangeName, message.First(), receiveTime, originalData)
                        .WithStreamId("SpotAccount")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );

            return CallResult.Ok();
        }

        public CallResult HandleOrderUpdate(SocketConnection connection, DateTime receiveTime, string? originalData, ToobitOrderUpdate[] message)
        {
            DateTime? timestamp = message.Length > 0 ? message.Max(x => x.EventTime) : null;
            if (timestamp != null)
                _client.UpdateTimeOffset(timestamp.Value);


            _orderHandler?.Invoke(
                    new DataEvent<ToobitOrderUpdate[]>(ToobitExchange.ExchangeName, message, receiveTime, originalData)
                        .WithStreamId("SpotOrder")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );

            return CallResult.Ok();
        }

        public CallResult HandleUserTrade(SocketConnection connection, DateTime receiveTime, string? originalData, ToobitUserTradeUpdate[] message)
        {
            // Spot symbols: ETHUSDT, BTCUSDT, etc.
            // Futures symbols: BTC-SWAP-USDT, ETH-SWAP-USDT, etc.
            var spotTrades = message.Where(x => !x.Symbol.Contains("-")).ToArray();
            if (spotTrades.Length == 0)
                return CallResult.Ok();

            DateTime? timestamp = message.Length > 0 ? message.Max(x => x.EventTime) : null;
            if (timestamp != null)
                _client.UpdateTimeOffset(timestamp.Value);

            _userTradeHandler?.Invoke(
                    new DataEvent<ToobitUserTradeUpdate[]>(ToobitExchange.ExchangeName, spotTrades, receiveTime, originalData)
                        .WithStreamId("SpotUserTrade")
                        .WithUpdateType(SocketUpdateType.Update)
                        .WithDataTimestamp(timestamp, _client.GetTimeOffset())
                );

            return CallResult.Ok();
        }
    }
}
