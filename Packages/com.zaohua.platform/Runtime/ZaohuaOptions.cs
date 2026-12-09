using System;

namespace Zaohua.Platform
{
    public sealed class ZaohuaOptions
    {
        public ZaohuaOptions()
        {
            Capabilities = new ZaohuaCapability[0];
            RequestTimeout = TimeSpan.FromSeconds(10);
        }

        public ZaohuaCapability[] Capabilities { get; set; }

        public TimeSpan RequestTimeout { get; set; }
    }
}
