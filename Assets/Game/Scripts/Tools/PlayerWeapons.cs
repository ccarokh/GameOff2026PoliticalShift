using System;
using Interaction;
using Player;
using PoliticalShift.Voters;
using UnityEngine;

namespace PoliticalShift.Tools
{
    /**
     * What the scene needs to know about the player's weapons (#3548), whichever weapon it
     * is and whoever the spawned player is:
     *
     * - VoterAttacked: a weapon hit somebody - a hammer blow (#3526), a punch, a dart or the
     *   stream of the water pistol. The election supervisor and the guards at their posts
     *   watch for it: in their view that is an arrest, also when the hit does nothing to the
     *   voter any more (#3658: already wet, nerfed or lying on the floor - HitReaction.Ignored).
     *   Out of their view they may hear it (#3577, GameNoise) and turn round; a hit that does
     *   nothing is quieter (GameNoise.RepeatHit).
     * - AttackTarget: a weapon of the player hit one of the guards themselves (#3561,
     *   IPlayerAttackTarget) - he notices that whichever way he looks.
     * - AnyDrawn: one of the player's CONSPICUOUS weapons is drawn (the fists are not) - then
     *   a guard who sees him turns stern and it costs suspicion (GuardSeenRules, #3539).
     * - What every weapon checks before it strikes or shoots (BonkRules.CanSwing): whether the
     *   player looks at something used with the same button, a fade, the pause.
     */
    public static class PlayerWeapons
    {
        private static readonly System.Collections.Generic.List<IPlayerWeapon> s_Weapons = new();

        /// <summary>
        /// A truce: while it holds, weapons don't count - no attack is reported, no weapon is
        /// "drawn" for the guards, and foam darts nerf nobody. For a moment where everybody
        /// shoots for fun.
        /// </summary>
        public static bool Truce { get; set; }

        /// <summary>
        /// The cooldown between two swings or punches times this (#3571: a can of cola, the speed
        /// boost). 1 = as the weapon says.
        /// </summary>
        public static float CooldownFactor { get; set; } = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetTruce()
        {
            Truce = false;
            CooldownFactor = 1f;
        }

        /// <summary>How high above a hit voter's feet its hit is heard from (#3577): about its chest.</summary>
        public const float NoiseHeight = 1.1f;

        /// <summary>
        /// A weapon of the player hit a voter: the voter, its reaction, the player's eye position
        /// and the weapon - a guard who catches the player for it takes that one (#3677). Ignored
        /// too (#3658): the voter takes no notice, a guard who sees it does.
        /// </summary>
        public static event Action<VoterNpc, HitReaction, Vector3, PlayerAttack> VoterAttacked;

        /// <summary>
        /// Called by the weapons after a hit on a voter, whatever it did to the voter - not
        /// during a truce. <paramref name="attack"/> is the weapon. With <paramref name="heard"/>
        /// the hit is also a noise (<see cref="NoiseOf"/>); the water pistol makes it once per
        /// voter and stream.
        /// </summary>
        public static void ReportAttack(VoterNpc voter, HitReaction reaction, Vector3 playerEye, PlayerAttack attack, bool heard = true)
        {
            if (!Reports(voter != null, Truce))
            {
                return;
            }

            VoterAttacked?.Invoke(voter, reaction, playerEye, attack);

            // The hit (and the voter's cry) can be heard: a guard nearby turns to look (#3577).
            if (heard)
            {
                GameNoise.Make(voter.transform.position + Vector3.up * NoiseHeight, NoiseOf(reaction));
            }
        }

        /// <summary>Whether a hit on a voter is reported (#3658): any hit on one, never during a truce.</summary>
        public static bool Reports(bool voterHit, bool truce) => voterHit && !truce;

        /// <summary>How loud a hit is (#3658): a voter that takes no notice of it doesn't cry out, only the hit is heard.</summary>
        public static float NoiseOf(HitReaction reaction) => reaction == HitReaction.Ignored ? GameNoise.RepeatHit : GameNoise.Hit;

        /// <summary>Whether a hit on something besides a voter counts (#3561): only the player's, and never during a truce.</summary>
        public static bool CountsAsAttack(bool truce, bool byPlayer) => byPlayer && !truce;

        /// <summary>The thing the player may attack (a guard) that <paramref name="collider"/> belongs to, null if none.</summary>
        public static IPlayerAttackTarget FindAttackTarget(Collider collider)
        {
            return collider != null ? collider.GetComponentInParent<IPlayerAttackTarget>() : null;
        }

        /// <summary>
        /// A weapon of the player hit <paramref name="collider"/>: if it belongs to a guard
        /// (IPlayerAttackTarget), he takes the attack - not during a truce. True if he did.
        /// </summary>
        public static bool AttackTarget(Collider collider, PlayerAttack attack, Vector3 playerEye, Vector3 point)
        {
            return AttackTarget(FindAttackTarget(collider), attack, playerEye, point);
        }

        /// <summary>As <see cref="AttackTarget(Collider, PlayerAttack, Vector3, Vector3)"/>, for a target found already.</summary>
        public static bool AttackTarget(IPlayerAttackTarget target, PlayerAttack attack, Vector3 playerEye, Vector3 point)
        {
            if (target == null || !CountsAsAttack(Truce, true))
            {
                return false;
            }

            target.TakePlayerAttack(attack, playerEye, point);

            // The other guards hear it (#3577).
            GameNoise.Make(point, GameNoise.Hit);
            return true;
        }

        /// <summary>
        /// Whether <paramref name="player"/> has a weapon in his hands that a guard reacts to
        /// right now (#3539). The fists don't count - they are out from the first day on.
        /// </summary>
        public static bool AnyDrawn(Component player)
        {
            if (player == null || Truce)
            {
                return false;
            }

            // Asked every frame by every guard: no allocation, and weapons added later count at once.
            player.GetComponents(s_Weapons);
            foreach (IPlayerWeapon weapon in s_Weapons)
            {
                if (weapon.IsDrawn && weapon.Conspicuous)
                {
                    return true;
                }
            }

            return false;
        }

        /// <summary>
        /// The player looks at something the Interact button (left mouse button) uses right now,
        /// or uses it already - then the button belongs to that, not to the weapon. Something
        /// used with E (a booth) doesn't count, so a voter in front of its table can be hit.
        /// </summary>
        public static bool LooksAtUsable(PlayerController player)
        {
            PlayerInteractor interactor = player != null ? player.Interactor : null;
            Interactable current = interactor != null ? interactor.Current : null;
            return interactor != null
                   && (interactor.Active != null
                       || (current != null && current.Button == InteractionButton.Interact && current.CanInteract(player)));
        }

        /// <summary>The player camera fades (or is still dark).</summary>
        public static bool IsFading(PlayerController player)
        {
            PlayerCamera playerCamera = player != null ? player.Camera : null;
            return playerCamera != null && (playerCamera.IsFading || playerCamera.FadeAlpha > 0.01f);
        }

        /// <summary>The game is paused (time stopped or the pause menu).</summary>
        public static bool IsPaused => Time.timeScale <= 0f || (GameManager.Instance != null && GameManager.Instance.IsPaused);

        /// <summary>
        /// The first voter along a sphere cast from <paramref name="origin"/>, null if none or
        /// something else comes first (a wall shields what is behind it). Colliders of
        /// <paramref name="owner"/> and knocked-out voters (their ragdolls lie on the floor) are
        /// passed by. <paramref name="hit"/> is the first thing in the way, voter or not.
        /// </summary>
        public static VoterNpc FindVoter(Transform owner, Vector3 origin, Vector3 direction, float radius, float range,
            RaycastHit[] buffer, out RaycastHit hit, out bool hitSomething)
        {
            return FindVoter(owner, origin, direction, radius, range, buffer, out hit, out hitSomething, out _);
        }

        /// <summary>
        /// As above; <paramref name="lying"/> is the first knocked-out voter the cast passed by
        /// on its way (#3658) - not hit, but a guard who sees the blow on him counts it.
        /// </summary>
        public static VoterNpc FindVoter(Transform owner, Vector3 origin, Vector3 direction, float radius, float range,
            RaycastHit[] buffer, out RaycastHit hit, out bool hitSomething, out VoterNpc lying)
        {
            hit = default;
            hitSomething = false;
            lying = null;
            int count = Physics.SphereCastNonAlloc(origin, radius, direction, buffer, range, ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(buffer, 0, count, HitDistanceComparer.Instance);

            for (int i = 0; i < count; i++)
            {
                Collider collider = buffer[i].collider;
                if (collider == null || (owner != null && collider.transform.IsChildOf(owner)))
                {
                    continue;
                }

                VoterNpc voter = collider.GetComponentInParent<VoterNpc>();
                if (voter != null && voter.State == VoterState.KnockedOut)
                {
                    if (lying == null)
                    {
                        lying = voter;
                    }

                    continue;
                }

                hit = buffer[i];
                hitSomething = true;
                return voter;
            }

            return null;
        }

        private sealed class HitDistanceComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly HitDistanceComparer Instance = new();

            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
