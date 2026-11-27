using UnityEngine.UI;

/**
 * The LocalizeTextChildren class is responsible for localizing text elements
 * within a Unity UI hierarchy. It achieves this by using the name of each Text
 * component as a key to retrieve corresponding localized text. The class leverages
 * a base implementation to handle multiple child elements and relies on a
 * localization system to fetch and apply translated content.
 */
public class LocalizeTextChildren : AbstractLocalizeTextComponentChildren < Text >
{
    #region Protected

    protected override void Localize( Text textElement )
    {
        string key = textElement.name;

        string localizedText = GetLocalizedTextFor( key, m_PrintWarnings );

        if ( localizedText != null )
        {
            textElement.text = localizedText;
        }
    }

    #endregion
}