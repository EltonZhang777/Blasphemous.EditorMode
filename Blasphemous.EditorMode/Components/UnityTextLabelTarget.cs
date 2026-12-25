using UnityEngine.UI;

namespace Blasphemous.EditorMode.Components;

/// <summary>Writes label text into one Unity text component of the editor widget.</summary>
internal sealed class UnityTextLabelTarget : ITextLabelTarget
{
    private readonly Text _text;

    internal UnityTextLabelTarget(Text text)
    {
        _text = text;
    }

    /// <inheritdoc />
    public void SetLabelText(string text)
    {
        if (_text == null)
            return;

        _text.text = text ?? string.Empty;
    }
}