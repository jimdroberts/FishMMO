using System;
using FishMMO.Shared.Core;

namespace FishMMO.Shared
{
    /// <summary>
    /// Condition that checks if a character's bank contains a specific item template.
    /// </summary>
    [Serializable]
    [UnityEngine.Scripting.APIUpdating.MovedFrom(true, sourceNamespace: "FishMMO.Shared", sourceAssembly: "FishMMO.Shared")]
    public class HasBankItemCondition : BaseCondition
    {
        /// <summary>
        /// The ID of the item template to check for in the character's bank.
        /// </summary>
        public int ItemTemplateID;
        /// <summary>
        /// Evaluates whether the character (or event target) has the specified item in their bank.
        /// </summary>
        /// <param name="initiator">The character to check, or the fallback if no event target is present.</param>
        /// <param name="eventData">Optional event data that may provide a different character to check.</param>
        /// <returns>True if the character's bank contains the item; otherwise, false.</returns>
        public override bool Evaluate(ICharacter initiator, EventData eventData)
        {
            // Determine which character to check: use the event target if available, otherwise use the initiator.
            ICharacter characterToCheck = (eventData?.TargetCharacter ?? initiator);
            // Check if the character and bank controller exist.
            if (characterToCheck == null || !characterToCheck.TryGet(out IBankController bankController))
                return false;
            // Get the item template by ID.
            var template = BaseItemTemplate.Get<BaseItemTemplate>(ItemTemplateID);
            if (template == null) return false;
            // Check if the bank contains the item template.
            return bankController.ContainsItem(template);
        }
    }
}