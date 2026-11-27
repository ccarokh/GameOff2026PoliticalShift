using System.Collections.Generic;
using UnityEngine;

/**
 * This class provides a framework for localizing text components in a Unity scene.
 * It recursively localizes text elements under a transform, utilizing a string
 * table for translations and allowing exclusion of specific children via a list.
 * It includes an abstract method for custom localization logic and a warning
 * system to notify developers of missing translations.
 */
public abstract class AbstractLocalizeTextComponentChildren < TextComponent > : AbstractStringLocalization
{
    [SerializeField]
    protected bool m_PrintWarnings = true;

    [SerializeField]
    protected List < TextComponent > m_ChildrenToIgnore = new List < TextComponent >();

    public List < TextComponent > ChildrenToIgnore => m_ChildrenToIgnore;

    #region Public

    public bool AddIgnoredChild( TextComponent child )
    {
        if ( m_ChildrenToIgnore.Contains( child ) )
        {
            return false;
        }

        m_ChildrenToIgnore.Add( child );

        return true;
    }

    public bool RemoveIgnoredChild( TextComponent child )
    {
        if ( !m_ChildrenToIgnore.Contains( child ) )
        {
            return false;
        }

        return m_ChildrenToIgnore.Remove( child );
    }

    #endregion

    #region Protected

    protected abstract void Localize( TextComponent textElement );

    protected override void Localize()
    {
        if ( StringTable == null )
        {
            Debug.LogError( "Got no table." );

            return;
        }

        LocalizeChildrenRecursively( transform );
    }

    protected void LocalizeChildrenRecursively( Transform parent )
    {
        int childCount = parent.childCount;

        for ( int childIndex = 0; childIndex < childCount; childIndex++ )
        {
            Transform child = parent.GetChild( childIndex );

            TextComponent textElement = child.GetComponent < TextComponent >();

            if ( textElement != null && !m_ChildrenToIgnore.Contains( textElement ) )
            {
                Localize( textElement );
            }

            if ( child.childCount != 0 )
            {
                LocalizeChildrenRecursively( child );
            }
        }
    }

    #endregion
}
