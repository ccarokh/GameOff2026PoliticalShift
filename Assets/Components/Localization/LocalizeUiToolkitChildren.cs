using UnityEngine;
using UnityEngine.UIElements;

[DisallowMultipleComponent]
/**
 * The LocalizeUiToolkitChildren class is responsible for localizing UI elements
 * within a UIDocument in a Unity project. It recursively processes the visual
 * elements of the document, applying localized strings to text and text field
 * components. The class leverages a string table for translations and handles
 * specific UI element types with designated suffixes for placeholders and value
 * text.
 */
public class LocalizeUiToolkitChildren : AbstractStringLocalization
{
    [SerializeField]
    private UIDocument m_Document = null;

    public static string NoLocalizationClass = "no-localization";

    public static string TextFieldKeyPlaceholderSuffix = "Placeholder";

    public static string ToggleKeyValueTextSuffix = "ValueText";

    public UIDocument Document => m_Document;

    #region Protected

    protected override void Localize()
    {
        if (m_Document == null)
        {
            Debug.LogWarning("Document is null");

            return;
        }

        if (StringTable == null)
        {
            Debug.Log("Got no table.");

            return;
        }

        LocalizeChildrenRecursively(m_Document.rootVisualElement);
    }

    #endregion

    #region Private

    private void Localize(VisualElement next)
    {
        if (next is TextElement textElement)
        {
            LocalizeTextElement(textElement);

            return;
        }

        if (next is TextField textField)
        {
            LocalizeTextField(textField);

            return;
        }

        if (next is ProgressBar progressBar)
        {
            LocalizeProgressBar(progressBar);

            return;
        }

        if (next is RadioButtonGroup radioButtonGroup)
        {
            LocalizeRadioButtonGroup(radioButtonGroup);

            return;
        }

        if (next is Toggle toggle)
        {
            LocalizeToggle(toggle);

            return;
        }

        if (next is BindableElement bindableElement)
        {
            LocalizeBindableElementLabel(bindableElement);

            return;
        }
    }

    private void LocalizeBindableElementLabel(BindableElement bindableElement)
    {
        string localizedText = GetLocalizedTextFor(bindableElement.name, false);

        if (localizedText == null)
        {
            return;
        }

        foreach (VisualElement element in bindableElement.Children())
        {
            if (element is Label label)
            {
                label.text = localizedText;
            }
        }
    }

    private void LocalizeChildrenRecursively(VisualElement element)
    {
        if (element == null)
        {
            Debug.LogWarning("UI element is null!");

            return;
        }

        VisualElement.Hierarchy elementHierarchy = element.hierarchy;

        int childCount = elementHierarchy.childCount;

        for (int childIndex = 0; childIndex < childCount; childIndex++)
        {
            VisualElement child = elementHierarchy.ElementAt(childIndex);

            if (child.ClassListContains("unity-base-popup-field__text") || child.ClassListContains("unity-base-field__label"))
            {
                continue;
            }

            if (!child.ClassListContains(NoLocalizationClass))
            {
                Localize(child);
            }


            if (child.ClassListContains("unity-scroller")) 
            {
                continue;
            }

            if (child is ProgressBar progressBar)
            {
                continue;
            }

            VisualElement.Hierarchy childHierarchy = child.hierarchy;

            if (childHierarchy.childCount != 0)
            {
                LocalizeChildrenRecursively(child);
            }
        }
    }

    private void LocalizeProgressBar(ProgressBar progressBar)
    {
        if (progressBar.ClassListContains(NoLocalizationClass))
        {
            return;
        }

        LocalizeProgressBarRecursive(progressBar, progressBar.name);
    }

    private void LocalizeProgressBarRecursive(VisualElement element, string originalName)
    {
        if (element.childCount == 0)
        {
            Label label = element as Label;

            if (label != null)
            {
                label.text = GetLocalizedTextFor(originalName);
            }
        }

        for (int childIndex = 0; childIndex < element.childCount; childIndex++)
        {
            VisualElement child = element.ElementAt(childIndex);

            LocalizeProgressBarRecursive(child, originalName);
        }
    }

    private void LocalizeRadioButtonGroup(RadioButtonGroup radioButtonGroup)
    {
        string localizedText = GetLocalizedTextFor(radioButtonGroup.name);

        if (localizedText == null)
        {
            Debug.Log("No key for '" + radioButtonGroup.name + "'");

            return;
        }

        radioButtonGroup.label = localizedText;
    }

    private void LocalizeTextElement(TextElement textElement)
    {
        string localizedText = GetLocalizedTextFor(textElement.name);

        if (localizedText == null)
        {
            ReportMissingKey(textElement);

            return;
        }

        textElement.text = localizedText;
    }

    /// <summary>
    /// Describes a text element that has no localization key. Off by default.
    /// </summary>
    /// <remarks>
    /// Not a fault, which is why it is silent: an unnamed label - a separator, a slash
    /// between two counters, anything whose text is not words - has no key and is not
    /// supposed to have one. So this fired for a large share of every text element in
    /// every document, twice each, and ran over the whole tree again on every table load.
    /// <para>
    /// Two costs, and the second is the one that hurts. Each entry captures a managed
    /// stack trace and builds its message with a string.Join over the element's class
    /// list before anything decides whether it is wanted. And a console left holding
    /// thousands of entries makes every LATER Debug.Log slower, so a noisy scene start
    /// quietly taxes everything that logs during the fight afterwards.
    /// </para>
    /// </remarks>
    public static bool LogMissingKeys = false;

    private static void ReportMissingKey(TextElement textElement)
    {
        if (!LogMissingKeys)
            return;

        Debug.Log(
            $"Element info -> "
                + $"name: '{textElement.name}', "
                + $"type: {textElement.GetType().Name}, "
                + $"text: '{textElement.text}', "
                + $"viewDataKey: '{textElement.viewDataKey}', "
                + $"classList: '{string.Join(",", textElement.GetClasses())}' "
                + $"-> no key"
        );
    }

    private void LocalizeTextField(TextField textField)
    {
        string localizedText = GetLocalizedTextFor(textField.name);

        string localizedPlaceholderText = GetLocalizedTextFor(textField.name + TextFieldKeyPlaceholderSuffix);

        /*if (localizedText == null)
        {
            Debug.Log("No key for '" + textField.name + "'");

            return;
        }*/

        textField.label = localizedText;

        Debug.Log("PlaceholderLocalization Found: " + localizedPlaceholderText);

        if (localizedPlaceholderText != null)
        {
            textField.textEdition.placeholder = localizedPlaceholderText;
        }
    }

    private void LocalizeToggle(Toggle toggle)
    {
        // Both lookups are optional (unnamed toggles, controller-driven labels,
        // navigation proxies) - warn would bake the "KeyNotFound (...)" marker
        // string into the visible label/text instead of leaving it alone.
        string localizedLabel = GetLocalizedTextFor(toggle.name, false);

        string localizedValue = GetLocalizedTextFor(toggle.name + ToggleKeyValueTextSuffix, false);

        if (localizedLabel == null)
        {
            return;
        }

        toggle.label = localizedLabel;

        if (localizedValue != null)
        {
            toggle.text = localizedValue;
        }
    }

    #endregion
}
