using System;

namespace Zaohua.Platform
{
    public sealed class ZaohuaException : Exception
    {
        public ZaohuaException(string code, string message)
            : base(message)
        {
            Code = code;
        }

        public ZaohuaException(string code, string message, Exception innerException)
            : base(message, innerException)
        {
            Code = code;
        }

        public string Code { get; private set; }
    }
}
