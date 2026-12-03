using System;
using UnityEngine;

namespace NextnityStudio.SplineRoad
{
    [Serializable]
    public struct TreeRecord
    {
        private const float PositionTolerance = 1e-6f;

        [SerializeField] private Vector3 _position;
        [SerializeField] private float _widthScale;
        [SerializeField] private float _heightScale;
        [SerializeField] private float _rotation;
        [SerializeField] private int _prototypeIndex;
        [SerializeField] private Color32 _color;
        [SerializeField] private Color32 _lightmapColor;

        public TreeRecord(TreeInstance tree)
        {
            _position = tree.position;
            _widthScale = tree.widthScale;
            _heightScale = tree.heightScale;
            _rotation = tree.rotation;
            _prototypeIndex = tree.prototypeIndex;
            _color = tree.color;
            _lightmapColor = tree.lightmapColor;
        }

        public Vector3 Position => _position;

        public int PrototypeIndex => _prototypeIndex;

        /// <summary>
        /// A tree's identity is its prototype and its normalized position. Colors, scales and rotation are
        /// ignored because TerrainData may return slightly different values than the ones that were written.
        /// </summary>
        public bool Matches(TreeInstance tree)
        {
            if (_prototypeIndex != tree.prototypeIndex) return false;

            var delta = _position - tree.position;

            return delta.sqrMagnitude <= PositionTolerance * PositionTolerance;
        }

        public TreeInstance ToInstance()
        {
            return new TreeInstance
            {
                position = _position,
                widthScale = _widthScale,
                heightScale = _heightScale,
                rotation = _rotation,
                prototypeIndex = _prototypeIndex,
                color = _color,
                lightmapColor = _lightmapColor
            };
        }
    }
}
