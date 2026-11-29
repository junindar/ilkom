namespace AzureFoundry.DocAssistant.Core.Extraction;


public static class Masking
{
    private const char _dot = '\u2022';
    private const int _visibleChars = 4;

 
    public static string Mask(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return "";
        }

        var text = value.Trim();
        if (text.Length <= 2 * _visibleChars)
        {
            return new string(_dot, text.Length);
        }

        return new string(_dot, text.Length - _visibleChars) + text[^_visibleChars..];
    }
}
