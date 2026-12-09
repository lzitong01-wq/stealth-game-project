using System;
using System.Threading.Tasks;
using NUnit.Framework;

namespace Zaohua.Platform.Tests
{
    public sealed class ZaohuaPublicApiTests
    {
        [Test]
        public void OptionsHaveStableDefaults()
        {
            var options = new ZaohuaOptions();
            Assert.That(options.Capabilities, Is.Empty);
            Assert.That(options.RequestTimeout, Is.EqualTo(TimeSpan.FromSeconds(10)));
        }

        [Test]
        public void CapabilitySurfaceContainsTheFivePlatformCapabilities()
        {
            Assert.That(Enum.GetValues(typeof(ZaohuaCapability)).Length, Is.EqualTo(5));
        }

#if UNITY_EDITOR
        [Test]
        public async Task EditorInitializationReturnsPlatformUnavailable()
        {
            Assert.That(Zaohua.IsSupported, Is.False);
            ZaohuaException error = null;
            try
            {
                await Zaohua.InitializeAsync(new ZaohuaOptions());
                Assert.Fail("Editor initialization should report PlatformUnavailable.");
            }
            catch (ZaohuaException caught)
            {
                error = caught;
            }
            Assert.That(error.Code, Is.EqualTo("PlatformUnavailable"));
        }
#endif
    }
}
