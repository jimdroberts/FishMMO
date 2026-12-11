using FishNet.Connection;
using FishNet.Object;
using FishNet.Observing;
using System;
using System.Runtime.CompilerServices;
using UnityEngine;

namespace FishNet.Component.Observing
{
    /// <summary>
    /// When this observer condition is placed on an object, a client must be within the specified distance to view the object.
    /// </summary>
    [CreateAssetMenu(menuName = "FishNet/Observers/Distance Condition", fileName = "New Distance Condition")]
    public class DistanceCondition : ObserverCondition
    {
        #region Serialized.
        /// <summary>
        /// </summary>
        [Tooltip("Maximum distance a client must be within this object to see it.")]
        [SerializeField]
        private float _maximumDistance = 100f;
        /// <summary>
        /// Maximum distance a client must be within this object to see it.
        /// </summary>
        [Obsolete("Use Get/SetMaximumDistance.")]
        public float MaximumDistance
        {
            get => GetMaximumDistance();
            set => SetMaximumDistance(value);
        }

        /// <summary>
        /// Maximum distance a client must be within this object to see it.
        /// </summary>
        /// <returns></returns>
        public float GetMaximumDistance() => _maximumDistance;

        // FISHMMO EDIT: the hide margin, read by the /gm observer debug spheres to draw where objects disappear.
        /// <summary>How far beyond the maximum distance an observed object stays visible, as a fraction of it.</summary>
        public float GetHideDistancePercent() => _hideDistancePercent;

        /// <summary>
        /// Sets the maximum distance value.
        /// </summary>
        /// <param name = "value">New value.</param>
        public void SetMaximumDistance(float value)
        {
            _maximumDistance = value;
            _sqrMaximumDistance = _maximumDistance * _maximumDistance;

            float maxDistanceHide = _maximumDistance * (1f + _hideDistancePercent);
            _sqrHideMaximumDistance = maxDistanceHide * maxDistanceHide;
        }

        /// <summary>
        /// Additional percent of distance client must be until this object is hidden. For example, if distance was 100f and percent was 0.5f the client must be 150f units away before this object is hidden again. This can be useful for keeping objects from regularly appearing and disappearing.
        /// </summary>
        [Tooltip("Additional percent of distance client must be until this object is hidden. For example, if distance was 100f and percent was 0.5f the client must be 150f units away before this object is hidden again. This can be useful for keeping objects from regularly appearing and disappearing.")]
        [Range(0f, 1f)]
        [SerializeField]
        private float _hideDistancePercent = 0.1f;
        #endregion

        #region Private.
        /// <summary>
        /// MaximumDistance squared for faster checks.
        /// </summary>
        private float _sqrMaximumDistance;
        /// <summary>
        /// Distance to hide object at.
        /// </summary>
        private float _sqrHideMaximumDistance;
        /// <summary>FISHMMO EDIT: this object's position as read in the timed pass numbered <see cref="_passStamp"/>.</summary>
        private Vector3 _passPosition;
        private uint _passStamp;
        /// <summary>FISHMMO EDIT: the last viewer's position read in the timed pass numbered <see cref="_viewerStamp"/>. Main thread only.</summary>
        private static Vector3 _viewerPosition;
        private static uint _viewerStamp;
        private static NetworkConnection _viewer;
        private static NetworkObject _viewerObject;
        #endregion

        private void Awake()
        {
            SetMaximumDistance(_maximumDistance);
        }

        /// <summary>
        /// Returns if the object which this condition resides should be visible to connection.
        /// </summary>
        /// <param name = "connection">Connection which the condition is being checked for.</param>
        /// <param name = "currentlyAdded">True if the connection currently has visibility of this object.</param>
        /// <param name = "notProcessed">True if the condition was not processed. This can be used to skip processing for performance. While output as true this condition result assumes the previous ConditionMet value.</param>
        public override bool ConditionMet(NetworkConnection connection, bool currentlyAdded, out bool notProcessed)
        {
            // If here then checks are being processed.
            notProcessed = false;

            float sqrMaximumDistance = currentlyAdded ? _sqrHideMaximumDistance : _sqrMaximumDistance;
            // FISHMMO EDIT: in the timed pass, this object's position and the viewer's are read once a pass (see ServerObjects.CacheTimedPassReads).
            uint stamp = FishNet.Managing.Server.ServerObjects.TimedPassStamp;
            Vector3 thisPosition;
            if (stamp == 0u)
            {
                thisPosition = NetworkObject.CachedTransform.position; // FISHMMO EDIT: cached transform.
            }
            else
            {
                if (_passStamp != stamp)
                {
                    _passPosition = NetworkObject.CachedTransform.position;
                    _passStamp = stamp;
                }
                thisPosition = _passPosition;
            }
            // FISHMMO EDIT: a connection with one object is asked about that one, without enumerating the set.
            if (connection.Objects.Count == 1 && connection.FirstObject is NetworkObject only)
            {
                if (stamp == 0u)
                    return Vector3.SqrMagnitude(only.CachedTransform.position - thisPosition) <= sqrMaximumDistance;
                // The pass visits a connection's pairs one after another (connections outside, objects inside).
                if (_viewerStamp != stamp || !ReferenceEquals(_viewer, connection) || !ReferenceEquals(_viewerObject, only))
                {
                    _viewerPosition = only.CachedTransform.position;
                    _viewerStamp = stamp;
                    _viewer = connection;
                    _viewerObject = only;
                }
                return Vector3.SqrMagnitude(_viewerPosition - thisPosition) <= sqrMaximumDistance;
            }

            foreach (NetworkObject nob in connection.Objects)
            {
                // If within distance.
                if (Vector3.SqrMagnitude(nob.CachedTransform.position - thisPosition) <= sqrMaximumDistance) // FISHMMO EDIT: cached transform.
                    return true;
            }

            /* If here no client objects are within distance. */
            return false;
        }

        /// <summary>
        /// Type of condition this is. Certain types are handled different, such as Timed which are checked for changes at timed intervals.
        /// </summary>
        /// <returns></returns>
        public override ObserverConditionType GetConditionType() => ObserverConditionType.Timed;
    }
}