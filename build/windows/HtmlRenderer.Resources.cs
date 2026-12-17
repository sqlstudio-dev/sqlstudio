// Keep the legacy renderer API, embedding its two images without serialized
// System.Drawing objects from the .NET Framework resource generator.
namespace HtmlRenderer.Properties
{
    internal static class Resources
    {
        internal static System.Drawing.Bitmap ErrorImage { get { return Load("errorimage.png"); } }
        internal static System.Drawing.Bitmap LoadImage { get { return Load("loadimage.png"); } }

        private static System.Drawing.Bitmap Load(string name)
        {
            using (var stream = typeof(Resources).Assembly.GetManifestResourceStream("HtmlRenderer." + name))
            using (var image = new System.Drawing.Bitmap(stream))
                return new System.Drawing.Bitmap(image);
        }
    }
}
