using GameKit.Dependencies.Utilities;
using System;
using System.Collections.Generic;
using UnityEngine;
using TimeManagerCls = FishNet.Managing.Timing.TimeManager;

namespace FishNet.Component.Prediction
{
    public abstract class NetworkCollider : NetworkColliderBase
    {
        /// <summary>
        /// Called when another collider enters this collider.
        /// </summary>
        public event Action<Collider, uint> OnEnter;
        /// <summary>
        /// Called when another collider stays in this collider.
        /// </summary>
        public event Action<Collider, uint> OnStay;
        /// <summary>
        /// Called when another collider exits this collider.
        /// </summary>
        public event Action<Collider, uint> OnExit;
        /// <summary>
        /// The colliders on this object.
        /// </summary>
        private Collider[] _colliders;
        /// <summary>
        /// The hits from the last check.
        /// </summary>
        private Collider[] _hits;
        /// <summary>
        /// Colliders which are entered for a tick, be it stay or for the first time.
        /// </summary>
        private Dictionary<uint, HashSet<Collider>> _enteredColliders;

        protected override void Awake()
        {
            base.Awake();

            _enteredColliders = CollectionCaches<uint, HashSet<Collider>>.RetrieveDictionary();

            _hits = CollectionCaches<Collider>.RetrieveArray();
            if (_hits.Length < MaximumSimultaneousHits)
                _hits = new Collider[MaximumSimultaneousHits];
        }

        public override void OnStopNetwork()
        {
            base.OnStopNetwork();

            StoreEnteredColliders(keepDictionary: true);
            _enteredColliders?.Clear();
            ForgetHitIds(); // FISHMMO EDIT
        }

        protected override void OnDestroy()
        {
            base.OnDestroy();

            ForgetHitIds(); // FISHMMO EDIT
            StoreEnteredColliders(keepDictionary: false);
            CollectionCaches<Collider>.StoreAndDefault(ref _hits, _hits.Length);
        }

        /// <summary>
        /// Called by the PredictionManager immediately before a reconcile begins.
        /// </summary>
        protected override void PredictionManager_OnPostPhysicsTransformSync(uint clientTick, uint serverTick)
        {
            if (IsStopping)
                return;

            ForgetHitIds(); // FISHMMO EDIT
            if (clientTick > 0)
            {
                List<uint> keysToRemove = CollectionCaches<uint>.RetrieveList();

                uint maximumTick = clientTick - 2;
                foreach (uint enteredTick in _enteredColliders.Keys)
                {
                    if (enteredTick < maximumTick)
                        keysToRemove.Add(enteredTick);
                }

                foreach (uint tick in keysToRemove)
                {
                    HashSet<Collider> colliders = _enteredColliders[tick];
                    CollectionCaches<Collider>.Store(colliders);

                    _enteredColliders.Remove(tick);
                }

                CollectionCaches<uint>.Store(keysToRemove);
            }

            /* Call base only after removing old entries. This ensures old entries are removed
             * before CheckColliders is called. */
            base.PredictionManager_OnPostPhysicsTransformSync(clientTick, serverTick);
        }

        /// <summary>
        /// Removes a client from the entered state, if present.
        /// </summary>
        /// <remarks>This may be used to force OnEnter to trigger again while previously ignored, such as if collisions were time restricted.</remarks>
        public void RemoveEnteredCollider(Collider c)
        {
            ForgetHitIds(); // FISHMMO EDIT
            List<uint> keysToRemove = CollectionCaches<uint>.RetrieveList();
            
            foreach (KeyValuePair<uint, HashSet<Collider>> kvp in _enteredColliders)
            {
                kvp.Value.Remove(c);
                
                if (kvp.Value.Count == 0)
                    keysToRemove.Add(kvp.Key);
            }
            
            foreach (uint tick in keysToRemove)
            {
                HashSet<Collider> colliders = _enteredColliders[tick];
                CollectionCaches<Collider>.Store(colliders);

                _enteredColliders.Remove(tick);
            }

            CollectionCaches<uint>.Store(keysToRemove);
        }

        /// <summary>
        /// FISHMMO EDIT: the server discards the previous tick's entries after each check, so any entry left means
        /// something was inside at the last check.
        /// </summary>
        protected override bool HasEnteredColliders => _enteredColliders == null || _mayHaveEntered;

        /// <summary>
        /// FISHMMO EDIT: false only when no entry is left. Kept on this object so that the many triggers nothing is in are asked
        /// without reading their dictionaries. Entries are only added in CheckColliders, which settles it; those removed
        /// elsewhere leave it true until the next check.
        /// </summary>
        private bool _mayHaveEntered = true;

        /// <summary>FISHMMO EDIT: what a batched walk does with a collider (<see cref="NetworkColliderPostPhysicsList.BatchServerQueries"/>).</summary>
        internal enum ServerCheck : byte
        {
            /// <summary>It runs its own check.</summary>
            Own,
            /// <summary>Its check is skipped (<see cref="NetworkColliderBase.SkipEmptyServerCheck"/>).</summary>
            Skip,
            /// <summary>Its overlap is in the batch.</summary>
            Asked,
        }

        /// <summary>FISHMMO EDIT: this collider's overlap in the batch of the walk under way.</summary>
        private int _preparedQuery;

        /// <summary>
        /// FISHMMO EDIT: adds this collider's overlap to a walk's batch when it is a server's single box; anything else runs its
        /// own check in its turn.
        /// </summary>
        internal ServerCheck PrepareServerCheck(NetworkColliderQueries queries)
        {
            if (IsStopping || !IsServerStarted)
                return ServerCheck.Own;
            if (SkipEmptyServerCheck != null && !HasEnteredColliders && SkipEmptyServerCheck())
                return ServerCheck.Skip;
            if (_colliders == null || _colliders.Length != 1 || _colliders[0] is not BoxCollider box || !TryPrepareColliderCheck(TimeManager.LocalTick))
                return ServerCheck.Own;
            if (!box.enabled || IsTrigger != box.isTrigger)
                return ServerCheck.Own;

            GetBoxQuery(box, out Vector3 center, out Vector3 halfExtents);
            _preparedQuery = queries.Add(gameObject.scene.GetPhysicsScene(), center, halfExtents, transform.rotation, InteractableLayers);
            return ServerCheck.Asked;
        }

        /// <summary>FISHMMO EDIT: the check, with what the batch found.</summary>
        internal void RunPreparedCheck(NetworkColliderQueries queries)
        {
            // Stopped by a callback earlier in the walk.
            if (IsStopping)
                return;
            uint localTick = TimeManager.LocalTick;
            if (_hits.Length < queries.MaximumHits)
                _hits = new Collider[queries.MaximumHits];
            RepeatedHitsMode repeatedHits = RepeatedHits;
            HashSet<Collider> repeatedSet = null;
            bool repeated = repeatedHits != RepeatedHitsMode.Off && HitsRepeat(queries, localTick, out repeatedSet);
            if (repeated && repeatedHits == RepeatedHitsMode.On)
            {
                // The same ids, so the same colliders: what TryStaySame finds when it reads them all.
                _hitIdsTick = localTick;
                Stay(repeatedSet, localTick);
                return;
            }
            int hits = queries.Read(_preparedQuery, _hits);
            if (hits < 0)
            {
                queries.ReadMore();
                CheckColliders(localTick);
                return;
            }
            // Kept before any callback runs: one that changes the entered sets forgets them again.
            if (repeatedHits != RepeatedHitsMode.Off)
                KeepHitIds(queries, localTick);
            bool stayed = TryStaySame(hits, localTick);
            if (repeated)
            {
                RepeatedHitsChecked++;
                if (!stayed)
                    RepeatedHitsWrong++;
            }
            if (stayed)
                return;
            HashSet<Collider> current = CollectionCaches<Collider>.RetrieveHashSet();
            AddHits(current, _colliders[0], hits);
            ApplyCheck(localTick, current);
        }

        /// <summary>
        /// FISHMMO EDIT: the same colliders as at the last tick's check: everything stays. The last tick's set becomes this one's,
        /// where a new one was filled and compared with it both ways. One overlap never finds a collider twice.
        /// </summary>
        private bool TryStaySame(int hits, uint localTick)
        {
            if (hits == 0 || localTick <= 1 || !_enteredColliders.TryGetValue(localTick - 1, out HashSet<Collider> last) || _enteredColliders.ContainsKey(localTick))
                return false;
            Collider self = _colliders[0];
            int count = 0;
            for (int i = 0; i < hits; i++)
            {
                Collider hit = _hits[i];
                if (hit == null || hit == self)
                    continue;
                if (!last.Contains(hit))
                    return false;
                count++;
            }
            if (count == 0 || count != last.Count)
                return false;

            Stay(last, localTick);
            return true;
        }

        /// <summary>FISHMMO EDIT: split from TryStaySame: the last tick's set, the same as this tick's, becomes this one's; everybody in it stays.</summary>
        private void Stay(HashSet<Collider> last, uint localTick)
        {
            _enteredColliders.Remove(localTick - 1);
            _enteredColliders[localTick] = last;
            _mayHaveEntered = true;
            if (OnStay != null)
            {
                foreach (Collider c in last)
                    OnStay?.Invoke(c, localTick);
            }
            _mayHaveEntered = _enteredColliders.Count > 0;
        }

        /// <summary>FISHMMO EDIT: how a batched server check treats an overlap that found what the last tick's found.</summary>
        public enum RepeatedHitsMode : byte
        {
            /// <summary>Every hit is read (each an id lookup and a store) and compared with the last tick's set.</summary>
            Off = 0,
            /// <summary>
            /// When the overlap found the same collider ids, in the same order, as the batched check of the tick before, and
            /// nothing has touched the set that check left since, the set stays without a hit being read.
            /// </summary>
            On = 1,
            /// <summary>Every hit is read, as <see cref="Off"/>; where <see cref="On"/> would have kept the set, a check that did not keep it is counted.</summary>
            Check = 2,
        }

        /// <summary>
        /// FISHMMO EDIT: see <see cref="RepeatedHitsMode"/>. Exact: an id names one collider for the life of the process, so
        /// the same ids are the same colliders, and the set the last check left was made from exactly them (any other change
        /// to the sets forgets the ids, <see cref="ForgetHitIds"/>), which is what TryStaySame finds after reading them all.
        /// What it saves is reading each hit: a lookup of its collider and a store into the hit buffer, which at 2,000
        /// players in regions was about 0.3 ms a tick, nearly all of it cache misses on colliders.
        /// </summary>
        public static RepeatedHitsMode RepeatedHits = RepeatedHitsMode.Off;

        /// <summary>FISHMMO EDIT: overlaps <see cref="RepeatedHitsMode.On"/> would have kept without reading, in <see cref="RepeatedHitsMode.Check"/>.</summary>
        public static long RepeatedHitsChecked { get; private set; }

        /// <summary>FISHMMO EDIT: of <see cref="RepeatedHitsChecked"/>, those whose full check did not keep the set.</summary>
        public static long RepeatedHitsWrong { get; private set; }

        /// <summary>FISHMMO EDIT: the ids the last batched check found, in order, and the tick it ran on; valid while <see cref="_hitIdsKept"/>.</summary>
        private EntityId[] _hitIds;
        private int _hitIdCount;
        private uint _hitIdsTick;
        private bool _hitIdsKept;

        /// <summary>FISHMMO EDIT: the entered sets changed other than by a batched check: the ids kept no longer describe them.</summary>
        private void ForgetHitIds() => _hitIdsKept = false;

        /// <summary>FISHMMO EDIT: keeps the ids box this collider asked for found this tick.</summary>
        private void KeepHitIds(NetworkColliderQueries queries, uint localTick)
        {
            _hitIdCount = queries.CopyIds(_preparedQuery, ref _hitIds);
            _hitIdsTick = localTick;
            _hitIdsKept = _hitIdCount > 0;
        }

        /// <summary>
        /// FISHMMO EDIT: true when this tick's box found the ids the last tick's batched check found and kept a set from,
        /// untouched since, with somebody in it: TryStaySame would keep that set. <paramref name="last"/> is it.
        /// </summary>
        private bool HitsRepeat(NetworkColliderQueries queries, uint localTick, out HashSet<Collider> last)
        {
            last = null;
            if (!_hitIdsKept || localTick <= 1 || _hitIdsTick != localTick - 1)
                return false;
            if (!_enteredColliders.TryGetValue(localTick - 1, out last) || last == null || last.Count == 0 || _enteredColliders.ContainsKey(localTick))
                return false;
            return queries.SameIds(_preparedQuery, _hitIds, _hitIdCount);
        }

        /// <summary>FISHMMO EDIT: split from CheckColliders.</summary>
        private void AddHits(HashSet<Collider> current, Collider col, int hits)
        {
            for (int i = 0; i < hits; i++)
            {
                Collider hit = _hits[i];
                if (hit == null || hit == col)
                    continue;

                /* An object may be hit through several of its own colliders; it should only be
                 * reported once. The collider with the lowest instanceId represents the object,
                 * a stable choice across ticks so a single object never causes duplicate
                 * enter/exit callbacks. */
                // if (IsDuplicateObjectHit(hit, i, hits, col))
                //     continue;

                current.Add(hit);
            }
        }

        /// <summary>
        /// Checks for any collider changes;
        /// </summary>
        protected override void CheckColliders(uint localTick)
        {
            // FISHMMO EDIT: a check of its own leaves sets made from no batch's ids.
            ForgetHitIds();
            // Initial checks failed.
            if (!TryPrepareColliderCheck(localTick))
                return;

            HashSet<Collider> current = CollectionCaches<Collider>.RetrieveHashSet();

            /* Previous may not be set here if there were
             * no collisions during the previous tick. */

            // The rotation of the object for box colliders.
            Quaternion rotation = transform.rotation;

            // Check each collider for triggers.
            foreach (Collider col in _colliders)
            {
                if (!col.enabled)
                    continue;
                if (IsTrigger != col.isTrigger)
                    continue;

                // Number of hits from the checks.
                int hits;
                if (col is SphereCollider sphereCollider)
                    hits = GetSphereColliderHits(sphereCollider, InteractableLayers);
                else if (col is CapsuleCollider capsuleCollider)
                    hits = GetCapsuleColliderHits(capsuleCollider, InteractableLayers);
                else if (col is BoxCollider boxCollider)
                    hits = GetBoxColliderHits(boxCollider, rotation, InteractableLayers);
                else
                    hits = 0;

                /* Check hits for enter/exit callbacks. */
                AddHits(current, col, hits);
            }

            ApplyCheck(localTick, current);
        }

        /// <summary>FISHMMO EDIT: split from CheckColliders: raises the callbacks for what a check found.</summary>
        private void ApplyCheck(uint localTick, HashSet<Collider> current)
        {
            /* If the colliders already exist then the tick is being
             * run again, which would indicate this is being run during a reconcile.
             *
             * Since this key will have its data replaced with current, store the prior collection.*/
            if (_enteredColliders.TryGetValueIL2CPP(localTick, out HashSet<Collider> enteredColliders))
            {
                CollectionCaches<Collider>.Store(enteredColliders);
                _enteredColliders.Remove(localTick);
            }

            const uint unsetLastTick = uint.MaxValue;
            uint lastTick = localTick > 1 ? localTick - 1 : unsetLastTick;

            _enteredColliders.TryGetValueIL2CPP(lastTick, out HashSet<Collider> lastEnteredColliders);

            /* If there are entered colliders then
             * update enteredColliders for the tick. */
            if (current.Count > 0)
            {
                _mayHaveEntered = true; // FISHMMO EDIT
                _enteredColliders[localTick] = current;

                /* If there were no colliders last tick
                 * then without a doubt enter should be called since
                 * the collider could not possibly be present already. */
                if (lastEnteredColliders == null)
                {
                    //Invoke OnEnter for every collider in current.
                    foreach (Collider c in current)
                        InvokeOnEnter(c, localTick);
                }
                /* If the last collection is found then
                 * check to invoke Enter or Stay. */
                else
                {
                    foreach (Collider c in current)
                    {
                        if (lastEnteredColliders.Contains(c))
                            OnStay?.Invoke(c, localTick);
                        else
                            InvokeOnEnter(c, localTick);
                    }
                }
            }
            //If current is empty the collection can be stored.
            else
            {
                CollectionCaches<Collider>.Store(current);
            }

            /* Check to invoke OnExit. */
            if (lastEnteredColliders != null)
            {
                /* If current does not have the colliders from
                 * the last tick, then an exit has occurred. */
                foreach (Collider c in lastEnteredColliders)
                {
                    if (!current.Contains(c))
                        OnExit?.Invoke(c, localTick);
                }
            }

            /* If the server is started the lastEnteredColliders can
             * be discarded since the server will never reconcile, and
             * will never need to check them again. */
            if (IsServerStarted)
            {
                if (lastTick is not unsetLastTick && _enteredColliders.TryGetValueIL2CPP(lastTick, out HashSet<Collider> lEnteredColliders))
                {
                    CollectionCaches<Collider>.Store(lEnteredColliders);
                    _enteredColliders.Remove(lastTick);
                }
            }
            _mayHaveEntered = _enteredColliders.Count > 0; // FISHMMO EDIT
        }

        /// <summary>
        /// Invokes OnEnter, and OnStay if configured.
        /// </summary>
        private void InvokeOnEnter(Collider c, uint tick)
        {
            OnEnter?.Invoke(c, tick);

            if (InvokeStayOnEnter)
                OnStay?.Invoke(c, tick);
        }

        /// <summary>
        /// Checks for Sphere collisions.
        /// </summary>
        /// <returns>Number of colliders hit.</returns>
        private int GetSphereColliderHits(SphereCollider sphereCollider, int layerMask)
        {
            sphereCollider.GetSphereOverlapParams(out Vector3 center, out float radius);
            radius += AdditionalSize;
            // FISHMMO EDIT: asked again with more room while the answer fills the buffer (GrowHits).
            int hits;
            do
                hits = gameObject.scene.GetPhysicsScene().OverlapSphere(center, radius, _hits, layerMask, QueryTriggerInteraction.UseGlobal);
            while (GrowHits(hits));
            return hits;
        }

        /// <summary>
        /// Checks for Capsule collisions.
        /// </summary>
        /// <returns>Number of colliders hit.</returns>
        private int GetCapsuleColliderHits(CapsuleCollider capsuleCollider, int layerMask)
        {
            capsuleCollider.GetCapsuleCastParams(out Vector3 start, out Vector3 end, out float radius);
            radius += AdditionalSize;
            // FISHMMO EDIT: see GrowHits.
            int hits;
            do
                hits = gameObject.scene.GetPhysicsScene().OverlapCapsule(start, end, radius, _hits, layerMask, QueryTriggerInteraction.UseGlobal);
            while (GrowHits(hits));
            return hits;
        }

        /// <summary>FISHMMO EDIT: the box asked for a collider, alone or in a batch.</summary>
        private void GetBoxQuery(BoxCollider boxCollider, out Vector3 center, out Vector3 halfExtents)
        {
            boxCollider.GetBoxOverlapParams(out center, out halfExtents);
            Vector3 additional = Vector3.one * AdditionalSize;
            halfExtents += additional;
        }

        /// <summary>
        /// Checks for Box collisions.
        /// </summary>
        /// <returns>Number of colliders hit.</returns>
        private int GetBoxColliderHits(BoxCollider boxCollider, Quaternion rotation, int layerMask)
        {
            GetBoxQuery(boxCollider, out Vector3 center, out Vector3 halfExtents);
            // FISHMMO EDIT: see GrowHits.
            int hits;
            do
                hits = gameObject.scene.GetPhysicsScene().OverlapBox(center, halfExtents, _hits, rotation, layerMask, QueryTriggerInteraction.UseGlobal);
            while (GrowHits(hits));
            return hits;
        }

        /// <summary>
        /// FISHMMO EDIT: doubles the hit buffer when a query filled it; true when the query must be asked again. A full buffer
        /// leaves out whoever the broadphase came to last, so the seventeenth player in a trigger was never in it, and one
        /// near the limit entered and left as the order changed. MaximumSimultaneousHits is where the buffer starts.
        /// </summary>
        private bool GrowHits(int hits)
        {
            const int limit = 4096;
            if (hits < _hits.Length || _hits.Length >= limit)
                return false;
            _hits = new Collider[_hits.Length * 2];
            return true;
        }

        /// <summary>
        /// Returns true when another hit from the same check belongs to the same object as <paramref name = "hit"/> and represents that
        /// object, meaning this hit is a duplicate and should be ignored. The collider with the lowest instanceId is the representative,
        /// a stable choice across ticks so one object never registers through more than one of its colliders.
        /// </summary>
        /// <returns>True if this hit should be skipped as a duplicate of the same object.</returns>
        private bool IsDuplicateObjectHit(Collider hit, int index, int hitCount, Collider self)
        {
            for (int i = 0; i < hitCount; i++)
            {
                if (i == index)
                    continue;

                Collider other = _hits[i];
                if (other == null || other == self || other == hit)
                    continue;

#if UNITY_6000_5_OR_NEWER
                if (IsSameObject(hit, other) && other.GetEntityId() < hit.GetEntityId())
#else
                if (IsSameObject(hit, other) && other.GetInstanceID() < hit.GetInstanceID())
#endif
                    return true;
            }

            return false;
        }

        /// <summary>
        /// Returns whether two colliders belong to the same object, grouped by their attached rigidbody when either has one and
        /// otherwise by their transform root.
        /// </summary>
        /// <returns>True if both colliders are on the same object.</returns>
        private static bool IsSameObject(Collider a, Collider b)
        {
            Rigidbody aRigidbody = a.attachedRigidbody;
            Rigidbody bRigidbody = b.attachedRigidbody;
            if (aRigidbody != null || bRigidbody != null)
                return aRigidbody == bRigidbody;

            return a.transform.root == b.transform.root;
        }

        /// <summary>
        /// Finds colliders on this object to check.
        /// </summary>
        /// <param name = "force">True to set colliders again even if already found. This action will clear stored collider states.</param>
        /// <returns>True if colliders should be found again.</returns>
        public override bool TryFindColliders(bool force = false)
        {
            if (!base.TryFindColliders(force))
                return false;

            ClearColliderDataHistory(invokeOnExit: true);
            _colliders = GetComponents<Collider>();

            return true;
        }

        /// <summary>
        /// Resets this NetworkBehaviour so that it may be added to an object pool.
        /// </summary>
        public override void ResetState(bool asServer)
        {
            ClearColliderDataHistory(invokeOnExit: true);
            base.ResetState(asServer);
        }

        /// <summary>
        /// Clears stored collider states.
        /// </summary>
        /// <param name = "invokeOnExit">True to invoke OnExit if a collider is stored in the OnEntered state. When called during a reconcile this used the current ClientReplayTick, otherwise uses LocalTick.</param>
        protected override void ClearColliderDataHistory(bool invokeOnExit)
        {
            ForgetHitIds(); // FISHMMO EDIT
            if (_enteredColliders == null)
                return;

            /* Data needs to exist to iterate, and managers are needed
             * to get the proper tick to invoke. */
            if (invokeOnExit)
            {
                uint largestTick = 0;
                foreach (uint tick in _enteredColliders.Keys)
                    largestTick = Math.Max(tick, largestTick);

                if (_enteredColliders.TryGetValueIL2CPP(largestTick, out HashSet<Collider> colliders))
                {
                    if (colliders != null)
                    {
                        foreach (Collider c in colliders)
                            OnExit?.Invoke(c, TimeManagerCls.UNSET_TICK);
                    }
                }
            }

            StoreEnteredColliders(keepDictionary: true);
            _enteredColliders.Clear();
        }

        /// <summary>
        /// Stores each Collider HashSet within EnteredColliders.
        /// </summary>
        private void StoreEnteredColliders(bool keepDictionary)
        {
            foreach (HashSet<Collider> colliders in _enteredColliders.Values)
                CollectionCaches<Collider>.Store(colliders);

            if (!keepDictionary)
                CollectionCaches<uint, HashSet<Collider>>.Store(_enteredColliders);
        }
    }
}