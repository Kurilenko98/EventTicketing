using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Infrastructure.Persistence.Outbox
{
    public class InboxMessage
    {
        public Guid MessageId { get; private set; }
        public string HandlerType { get; private set; } = null!;
        public DateTimeOffset ProcessedAt { get; private set; }

        public InboxMessage(Guid messageId, string handlerType, DateTimeOffset processedAt)
        {
            MessageId = messageId;
            HandlerType = handlerType;
            ProcessedAt = processedAt;
        }

        private InboxMessage() { }
    }
}
