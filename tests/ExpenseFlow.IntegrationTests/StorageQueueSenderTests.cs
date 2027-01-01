using System.Net;
using Azure.Core.Pipeline;
using Azure.Storage.Queues;
using ExpenseFlow.Infrastructure;

namespace ExpenseFlow.IntegrationTests;

public class StorageQueueSenderTests
{
    [Fact]
    public async Task Send_AsksForMessageThatNeverExpires()
    {
        var server = new FakeQueueServer(HttpStatusCode.Created);

        await server.CreateSender().SendAsync("payload", default);

        Assert.Contains("messagettl=-1", server.MessageRequest!.Query);
    }

    [Theory]
    [InlineData(HttpStatusCode.BadRequest, true)]
    [InlineData(HttpStatusCode.RequestEntityTooLarge, true)]
    [InlineData(HttpStatusCode.Forbidden, false)]
    [InlineData(HttpStatusCode.ServiceUnavailable, false)]
    public async Task Send_ReportsOnlyRefusedMessagesAsRejected(HttpStatusCode status, bool rejected)
    {
        var sender = new FakeQueueServer(status).CreateSender();

        var ex = await Assert.ThrowsAnyAsync<Exception>(() => sender.SendAsync("payload", default));

        Assert.Equal(rejected, ex is MessageRejectedException);
    }

    /// <summary>Accepts creating the queue and answers sent messages with the given status.</summary>
    private class FakeQueueServer(HttpStatusCode messageStatus) : HttpMessageHandler
    {
        public Uri? MessageRequest { get; private set; }

        public StorageQueueSender CreateSender()
        {
            var options = new QueueClientOptions { Transport = new HttpClientTransport(new HttpClient(this)) };
            options.Retry.MaxRetries = 0;
            return new StorageQueueSender(new QueueClient("UseDevelopmentStorage=true", "claim-decisions", options));
        }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            if (request.Method != HttpMethod.Post)
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Created));

            MessageRequest = request.RequestUri;
            return Task.FromResult(new HttpResponseMessage(messageStatus)
            {
                Content = new StringContent("""
                    <QueueMessagesList><QueueMessage>
                    <MessageId>1</MessageId><PopReceipt>r</PopReceipt>
                    <InsertionTime>Fri, 01 Jan 2027 00:00:00 GMT</InsertionTime>
                    <ExpirationTime>Fri, 31 Dec 9999 23:59:59 GMT</ExpirationTime>
                    <TimeNextVisible>Fri, 01 Jan 2027 00:00:00 GMT</TimeNextVisible>
                    </QueueMessage></QueueMessagesList>
                    """)
            });
        }
    }
}
