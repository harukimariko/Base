using UnityEngine;

namespace Base
{
    [RequireComponent(typeof(Camera))]
    public sealed class CameraFollow : MonoBehaviour
    {
        [SerializeField] private Transform _target;
        [SerializeField, Min(0f)] private float _followSpeed = 5f;

        private Vector3 _offset;

        private void Start()
        {
            if (_target != null)
                _offset = transform.position - _target.position;
        }

        private void LateUpdate()
        {
            if (_target == null)
                return;

            var destination = _target.position + _offset;
            var blend = 1f - Mathf.Exp(-_followSpeed * Time.deltaTime);
            transform.position = Vector3.Lerp(transform.position, destination, blend);
        }
    }
}
