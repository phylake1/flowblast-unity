// FlowBlast - iOS dokunsal geri bildirim koprusu.
// C# tarafi: Assets/_FlowBlast/Game/Feedback/Haptics.cs ([DllImport("__Internal")]).
// Uretec nesneleri bir kez olusturulup saklanir; her cagrida yeni nesne yaratilmaz.

#import <UIKit/UIKit.h>

static UISelectionFeedbackGenerator *fbSelection = nil;
static UIImpactFeedbackGenerator *fbImpactLight = nil;
static UIImpactFeedbackGenerator *fbImpactMedium = nil;
static UIImpactFeedbackGenerator *fbImpactHeavy = nil;
static UINotificationFeedbackGenerator *fbNotification = nil;

static void fbEnsureGenerators(void)
{
    if (fbSelection != nil) return;
    fbSelection = [[UISelectionFeedbackGenerator alloc] init];
    fbImpactLight = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleLight];
    fbImpactMedium = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleMedium];
    fbImpactHeavy = [[UIImpactFeedbackGenerator alloc] initWithStyle:UIImpactFeedbackStyleHeavy];
    fbNotification = [[UINotificationFeedbackGenerator alloc] init];
}

extern "C"
{
    void _fbHapticSelection(void)
    {
        fbEnsureGenerators();
        [fbSelection selectionChanged];
        [fbSelection prepare];
    }

    void _fbHapticImpact(int style)
    {
        fbEnsureGenerators();
        UIImpactFeedbackGenerator *generator = style <= 0 ? fbImpactLight : (style == 1 ? fbImpactMedium : fbImpactHeavy);
        [generator impactOccurred];
        [generator prepare];
    }

    void _fbHapticNotification(int type)
    {
        fbEnsureGenerators();
        UINotificationFeedbackType feedback = type <= 0 ? UINotificationFeedbackTypeSuccess
            : (type == 1 ? UINotificationFeedbackTypeWarning : UINotificationFeedbackTypeError);
        [fbNotification notificationOccurred:feedback];
        [fbNotification prepare];
    }
}
