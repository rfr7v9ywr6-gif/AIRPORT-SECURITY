using UnityEngine;

namespace AirportSecurity
{
    /// <summary>警察犬のハンドラーの見た目（起動時に制服の職員を作る）。</summary>
    public class DogHandlerVisual : MonoBehaviour
    {
        [SerializeField] Material uniform;
        public void Setup(Material u) => uniform = u;

        void Start()
        {
            var body = gameObject.AddComponent<PassengerBody>();
            body.Build(PassengerManager.Instance != null ? PassengerManager.Instance.Catalog : null, 7);
            body.SetUniform(uniform);
        }
    }
}
