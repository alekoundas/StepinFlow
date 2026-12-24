namespace Core.Enums
{
    // How the element under a click was found.
    public enum ElementFoundByEnum
    {
        MODEL,          // The detection model's rectangle
        APPLICATION,    // The edges its application gives, when the model had nothing to say
        FALLBACK,       // A box around the click, when neither had
        NOTHING,        // That box with nothing to see in it, as on an empty page
    }
}
