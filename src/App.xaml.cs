using System.Net;
using System.Windows;

namespace SilverPalaceArabicTools
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            ServicePointManager.SecurityProtocol =
                SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            base.OnStartup(e);
        }
    }
}
