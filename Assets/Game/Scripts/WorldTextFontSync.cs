using UnityEngine;
namespace Foraging {
    public class WorldTextFontSync : MonoBehaviour {
        public Font font;
        void Start(){if(font){var tm=GetComponent<TextMesh>();font.RequestCharactersInTexture(tm.text,48);GetComponent<MeshRenderer>().sharedMaterial=Art.TextMaterial(font);}}
    }
}
