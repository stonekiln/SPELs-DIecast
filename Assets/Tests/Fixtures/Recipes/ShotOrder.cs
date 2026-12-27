using UnityEngine;

namespace DIecast.Tests.Fixtures.Recipes
{
    // 文書（Documentation~ の Contract・Pooling）のコード例は、このフォルダから写す。コンパイルとテストで、例が古くならないようにする。
    // 生成のときに渡す引数。record にすると、値で比べられて中身が分かる。
    public sealed record ShotOrder(Vector2 Direction, float Speed);
}
