using UnityEngine;
using UnityEngine.EventSystems;

namespace FlowBlast.Game
{
    /// <summary>
    /// Butona basilinca hafifce ezilip, birakinca yaylanarak eski haline donmesini saglar.
    /// Kendi olcegini degil, ayri bir "pressScale" carpanini yonetir; boylece baska animasyonlarla
    /// (ornegin bosta nefes alma) cakismaz: hedef olcek = baseScale * idle * press.
    /// </summary>
    public sealed class SquishButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
    {
        [SerializeField, Range(0.7f, 1f)] private float pressedScale = 0.9f;
        [SerializeField, Min(1f)] private float stiffness = 380f;
        [SerializeField, Min(0f)] private float damping = 18f;

        private bool _pressed;
        private float _value = 1f;
        private float _velocity;

        /// <summary>Su anki basilma carpani (1 = normal). Disaridaki animasyon kendi olcegiyle carpar.</summary>
        public float Value => _value;

        public void OnPointerDown(PointerEventData eventData) => _pressed = true;
        public void OnPointerUp(PointerEventData eventData) => _pressed = false;
        public void OnPointerExit(PointerEventData eventData) => _pressed = false;

        private void OnDisable()
        {
            _pressed = false;
            _value = 1f;
            _velocity = 0f;
        }

        private void Update()
        {
            // Yay-sonumleyici: hedefe asip geri gelir, "jole" hissi verir
            float target = _pressed ? pressedScale : 1f;
            float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float force = (target - _value) * stiffness - _velocity * damping;
            _velocity += force * dt;
            _value += _velocity * dt;
        }
    }
}
