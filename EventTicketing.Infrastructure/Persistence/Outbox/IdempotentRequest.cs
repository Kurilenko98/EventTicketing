using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Infrastructure.Persistence.Outbox
{
    public class IdempotentRequest
    {
        public Guid Id { get; private set; } = Guid.NewGuid();
        public string Key { get; private set; } = null!;
        public string ResponseJson { get; private set; } = null!;
        public DateTimeOffset OccurredAt { get; private set; }

        public IdempotentRequest(string key, string responseJson, DateTimeOffset occurredAt)
        {
            Key = key;
            ResponseJson = responseJson;
            OccurredAt = occurredAt;
        }

        private IdempotentRequest() { }
    }
}
