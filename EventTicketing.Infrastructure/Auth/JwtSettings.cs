using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace EventTicketing.Infrastructure.Auth
{
    public class JwtSettings
    {
        public const string SectionName = "JwtSettings";

        public required string Key { get; init; }
        public required string Issuer { get; init; }
        public required string Audience { get; init; }
        public required int ExpireMinutes { get; init; }
    }
}
