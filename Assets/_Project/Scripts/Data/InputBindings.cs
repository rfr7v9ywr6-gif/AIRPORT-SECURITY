using UnityEngine;

namespace AirportSecurity
{
    /// <summary>
    /// キー配置（仕様書 3-1）。Input System のバインディング文字列で持つ。ここを書き換えればキーを変えられる。
    /// 設定画面からの変更は Phase 7 で追加する。
    /// </summary>
    [CreateAssetMenu(menuName = "Airport Security/Input Bindings", fileName = "InputBindings")]
    public class InputBindings : ScriptableObject
    {
        public string forward = "<Keyboard>/w";
        public string back = "<Keyboard>/s";
        public string left = "<Keyboard>/a";
        public string right = "<Keyboard>/d";
        public string look = "<Mouse>/delta";
        public string dash = "<Keyboard>/leftShift";
        public string interact = "<Keyboard>/e";
        public string inspect = "<Mouse>/leftButton";
        public string cancel = "<Mouse>/rightButton";
        public string info = "<Keyboard>/tab";
        public string menu = "<Keyboard>/escape";
        public string manual = "<Keyboard>/h";
    }
}
