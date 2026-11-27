namespace Interaction
{
    /// <summary>
    /// The button an interactable is used with. Which physical key that is lives in
    /// PlayerController (and is shown in the hint for the device in use). The order
    /// is serialized - only append new values.
    /// </summary>
    public enum InteractionButton
    {
        /// <summary>E / gamepad South (A, Cross) - "use", e.g. a computer.</summary>
        Use,

        /// <summary>Left mouse button / right trigger - interact with something by clicking.</summary>
        Interact,

        /// <summary>Right mouse button / left trigger - grab and hold something.</summary>
        Grab,
    }
}
