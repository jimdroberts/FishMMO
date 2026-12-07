using System;
using FishNet.Object;
using GameKit.Dependencies.Utilities;
using UnityEngine;
using UnityEngine.Serialization;
using TimeManagerCls = FishNet.Managing.Timing.TimeManager;

namespace FishNet.Component.Prediction
{
    public abstract class NetworkColliderBase : NetworkBehaviour, NetworkColliderPostPhysicsList.IMember // FISHMMO EDIT: IMember
    {
        /// <summary>
        /// True to run collisions for colliders which are triggers, false to run collisions for colliders which are not triggers.
        /// </summary>
        [HideInInspector]
        protected bool IsTrigger;
        /// <summary>
        /// Maximum number of simultaneous hits to check for. Larger values decrease performance but allow detection to work for more overlapping colliders. Typically the default value of 16 is more than sufficient.
        /// </summary>
        [FormerlySerializedAs("_maximumSimultaneousHits")]
        [Tooltip("Maximum number of simultaneous hits to check for. Larger values decrease performance but allow detection to work for more overlapping colliders. Typically the default value of 16 is more than sufficient.")]
        [SerializeField]
        protected ushort MaximumSimultaneousHits = 16;
        /// <summary>
        /// Units to extend collision traces by. This is used to prevent missed overlaps when colliders do not intersect enough.
        /// </summary>
        [FormerlySerializedAs("_additionalSize")]
        [Tooltip("Units to extend collision traces by. This is used to prevent missed overlaps when colliders do not intersect enough.")]
        [Range(0f, 100f)]
        [SerializeField]
        protected float AdditionalSize = 0.1f;
        /// <summary>
        /// Layers to trace on. When nothing, the layers which interact with this gameObject's layer in the collision matrix are used.
        /// </summary>
        [FormerlySerializedAs("_layers")]
        [Tooltip("Layers to trace on. When nothing, the layers which interact with this gameObject's layer in the collision matrix are used.")]
        [SerializeField]
        protected LayerMask Layers = (LayerMask)0;
        /// <summary>
        /// True to invoke OnStay when OnEnter fires.
        /// </summary>
        [Tooltip("True to invoke OnStay when OnEnter fires.")]
        [SerializeField]
        protected bool InvokeStayOnEnter;
        /// <summary>
        /// True if colliders have been searched for at least once.
        /// We cannot check the null state on _colliders because Unity has a habit of initializing collections on it's own.
        /// </summary>
        private bool _collidersFound;
        /// <summary>
        /// Last layer of the gameObject.
        /// </summary>
        private int _lastGameObjectLayer = -1;
        /// <summary>
        /// Interactable layers for the layer of this gameObject.
        /// </summary>
        [HideInInspector]
        protected int InteractableLayers;
        /// <summary>
        /// True if stopping or destroying.
        /// </summary>
        [HideInInspector]
        protected bool IsStopping;

        /// <summary>
        /// Returns the layers to trace on. When nothing, the layers which interact with this gameObject's layer are used.
        /// </summary>
        public LayerMask GetLayers() => Layers;

        /// <summary>
        /// Sets the layers to trace on. Use nothing to trace on the layers which interact with this gameObject's layer.
        /// </summary>
        public void SetLayers(LayerMask value)
        {
            Layers = value;
            // Forces interactable layers to be rebuilt from the gameObject's layer should value be nothing.
            _lastGameObjectLayer = -1;
        }

        protected virtual void Awake()
        {
            TryFindColliders(force: true);
        }

        public override void OnStartNetwork()
        {
            IsStopping = false;
            
            // Events needed by server and client.
            // FISHMMO EDIT: one shared subscription for every collider (NetworkColliderPostPhysicsList), not one each.
            _postPhysicsList = NetworkColliderPostPhysicsList.Join(TimeManager, this);
        }

        /// <summary>FISHMMO EDIT: the shared post-physics list this collider is on, or null.</summary>
        private NetworkColliderPostPhysicsList _postPhysicsList;

        /// <summary>FISHMMO EDIT: called by <see cref="NetworkColliderPostPhysicsList"/> after each physics simulation.</summary>
        void NetworkColliderPostPhysicsList.IMember.InvokePostPhysicsSimulation(float delta) => TimeManager_OnPostPhysicsSimulation(delta);

        /// <summary>FISHMMO EDIT: leaves the shared post-physics list, if on one.</summary>
        private void LeavePostPhysicsList()
        {
            _postPhysicsList?.Leave(this);
            _postPhysicsList = null;
        }

        public override void OnStartClient()
        {
            // Events only needed by the client.
            PredictionManager.OnPostPhysicsTransformSync += PredictionManager_OnPostPhysicsTransformSync;
        }

        public override void OnStopClient()
        {
            // Events only needed by the client.
            PredictionManager.OnPostPhysicsTransformSync -= PredictionManager_OnPostPhysicsTransformSync;
        }

        public override void OnStopNetwork()
        {
            IsStopping = true;
            
            LeavePostPhysicsList(); // FISHMMO EDIT
        }

        protected virtual void OnDestroy()
        {
            IsStopping = true;

            LeavePostPhysicsList(); // FISHMMO EDIT
            if (PredictionManager != null)
                PredictionManager.OnPostPhysicsTransformSync -= PredictionManager_OnPostPhysicsTransformSync;
        }
        
        protected virtual void PredictionManager_OnPostPhysicsTransformSync(uint clientTick, uint serverTick)
        {
            CheckColliders(clientTick);
        }

        /// <summary>
        /// When using TimeManager for physics timing, this is called immediately after the physics simulation has occured for the tick.
        /// While using Unity for physics timing, this is called during Update, only if a physics frame.
        /// This may be useful if you wish to run physics differently for stacked scenes.
        private void TimeManager_OnPostPhysicsSimulation(float delta)
        {
            // FISHMMO EDIT: (upstream PR feat/networkcollider-skip-empty-server-check) see SkipEmptyServerCheck.
            if (SkipEmptyServerCheck != null && !HasEnteredColliders && SkipEmptyServerCheck())
                return;
            uint tick = IsServerStarted || !PredictionManager.IsReconciling ? TimeManager.LocalTick : PredictionManager.ClientReplayTick;
            CheckColliders(tick);
        }

        /// <summary>
        /// FISHMMO EDIT: optional condition the server asks before a tick's check while nothing is inside. Returning true
        /// skips that check. An empty check invokes no callbacks, so skipping one is exact as long as true is returned only
        /// when nothing could be inside. A check with something inside always runs, so exits are never missed. Set it when the
        /// server starts and clear it when the server stops: it is not for clients, where checks are replayed with prediction.
        /// </summary>
        public System.Func<bool> SkipEmptyServerCheck { get; set; }

        /// <summary>FISHMMO EDIT: true if any collider was inside at the last check, or if this cannot be known.</summary>
        protected virtual bool HasEnteredColliders => true;
        
        /// <summary>
        /// Returns if colliders should be checked. If colliders can be checked data needed by all collider checks (2D and 3D) is set.
        /// </summary>
        /// <returns>True if collision checking should proceed, false if not.</returns>
        protected bool TryPrepareColliderCheck(uint tick)
        {
            if (IsStopping)
                return false;
            
            // Should not be possible as tick always starts on 1.
            if (tick == TimeManagerCls.UNSET_TICK)
                return false;

            /* Previous may not be set here if there were
             * no collisions during the previous tick. */

            // If layers are specified then do not use GOs layers, use specified.
            if (Layers != (LayerMask)0)
            {
                InteractableLayers = Layers;
            }
            // Use GOs layers.
            else
            {
                int currentLayer = gameObject.layer;
                if (_lastGameObjectLayer != currentLayer)
                {
                    _lastGameObjectLayer = currentLayer;
                    InteractableLayers = GetInteractableLayersValue(currentLayer);
                }
            }

            return true;
        }

        /// <summary>
        /// Returns the layers which interact with layer in the collision matrix. Used when Layers is nothing.
        /// </summary>
        protected virtual int GetInteractableLayersValue(int layer) => GameKit.Dependencies.Utilities.Layers.GetInteractableLayersValue(layer);

        /// <summary>
        /// Implement collider checking logic within this method.
        /// </summary>
        protected abstract void CheckColliders(uint localTick);

        /// <summary>
        /// Clears stored collider states.
        /// </summary>
        /// <param name = "invokeOnExit">True to invoke OnExit if a collider is stored in the OnEntered state. When called during a reconcile this used the current ClientReplayTick, otherwise uses LocalTick.</param>
        protected abstract void ClearColliderDataHistory(bool invokeOnExit);

        /// <summary>
        /// Finds colliders on this object to check.
        /// </summary>
        /// <param name = "force">True to set colliders again even if already found. This action will clear stored collider states.</param>
        /// <returns>True if colliders should be found again.</returns>
        public virtual bool TryFindColliders(bool force = false) => !_collidersFound || force;
    }
}