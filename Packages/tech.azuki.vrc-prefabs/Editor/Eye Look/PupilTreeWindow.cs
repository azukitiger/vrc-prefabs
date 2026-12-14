#if UNITY_EDITOR
namespace VAP.Editor {
    internal class PupilTreeWindow : BlinkTreeWindow {
        protected override BlinkTreeKind Kind => BlinkTreeKind.Pupil;
    }
}
#endif
