// Apple TV simulator only. On a real Apple TV the Siri Remote is a game controller, read through the Input System in
// TvPlatform.cs. In the simulator nothing arrives that way: arrow keys reach the app as UIKit physical keyboard
// events and Device Hub's remote buttons as UIPress events, neither of which Unity passes to the Input System, so
// the remote did nothing there. This watches the app's events and names each press to the app:
// UnitySendMessage(target, "OnSimPress", ...): a remote button as "left" | "right" | "up" | "down" | "ok" | "back",
// a keyboard key as "key:<HID usage>:<1 down | 0 up>", which the app feeds to its Input System keyboard.
// In a device build this file is an empty function.
#import <UIKit/UIKit.h>
#import <TargetConditionals.h>

extern void UnitySendMessage(const char *object, const char *method, const char *message);

#if TARGET_OS_SIMULATOR
#import <objc/runtime.h>

static NSString *target;
static void (*sendEventWas)(id, SEL, UIEvent *);

static void Say(NSString *what) { UnitySendMessage(target.UTF8String, "OnSimPress", what.UTF8String); }

// A keyboard key by its HID usage, down or up: the app puts it into its own keyboard.
static void SayKey(long usage, BOOL down) { Say([NSString stringWithFormat:@"key:%ld:%d", usage, down ? 1 : 0]); }

// The TV's keyboard (Unity's KeyboardDelegate and its text field) is up. The remote is then UIKit's: Device Hub's
// remote buttons arrive as presses (Select as a Return key press) and work the on-screen keys by themselves, so
// nothing here acts on them and the app is not told. Two things the simulator gets wrong are put right here:
//  - Device Hub's Select is not a remote Select (press type 4) but a keyboard Return (type 202, key 40), which the
//    TV's keyboard takes as Done: every click closed it. Here it does what a real Select does, on the key that has
//    the keyboard has picked out (SelectOnTvKeyboard).
//  - a letter typed on the Mac (a bare keyboard event that would do nothing) goes into the field; Backspace deletes.
static BOOL PuttrTvSelectTaken;   // the Return that is down was taken as a Select: its release is not UIKit's either

static UITextField *TvKeyboardField(void)
{
    Class kbClass = NSClassFromString(@"KeyboardDelegate");
    if (kbClass == Nil || ![kbClass respondsToSelector:NSSelectorFromString(@"Instance")]) return nil;
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Warc-performSelector-leaks"
    id kb = [kbClass performSelector:NSSelectorFromString(@"Instance")];
    if (kb == nil || ![kb respondsToSelector:NSSelectorFromString(@"getTextField")]) return nil;
    UITextField *field = [kb performSelector:NSSelectorFromString(@"getTextField")];
#pragma clang diagnostic pop
    return [field isKindOfClass:UITextField.class] && field.isFirstResponder ? field : nil;
}

// Select on the key the keyboard has picked out. The keyboard is one focus item (UIKeyboard); the key is its own
// affair: its layout view (UIKeyboardLayoutMonolith on tvOS 27) knows the current key and how to take it. Both are
// asked for by name, so a UIKit without them leaves the press to go on as it came (NO: Return, which is Done).
static BOOL SelectOnTvKeyboard(UITextField *field)
{
    id<UIFocusItem> item = [UIFocusSystem focusSystemForEnvironment:field].focusedItem;
    if (![(id)item isKindOfClass:UIView.class]) return NO;
    SEL current = NSSelectorFromString(@"currentKey"), take = NSSelectorFromString(@"takeKeyAction:");
    NSMutableArray<UIView *> *todo = [NSMutableArray arrayWithObject:(UIView *)item];
    while (todo.count > 0)
    {
        UIView *view = todo.lastObject;
        [todo removeLastObject];
        if ([view respondsToSelector:current] && [view respondsToSelector:take])
        {
#pragma clang diagnostic push
#pragma clang diagnostic ignored "-Warc-performSelector-leaks"
            id key = [view performSelector:current];
            if (key == nil) return NO;
            [view performSelector:take withObject:key];
#pragma clang diagnostic pop
            return YES;
        }
        [todo addObjectsFromArray:view.subviews];
    }
    return NO;
}

static BOOL TypeOnTvKeyboard(long usage, BOOL down)
{
    UITextField *field = TvKeyboardField();
    if (field == nil) return NO;
    if (usage == 40 || usage == 88) return down ? SelectOnTvKeyboard(field) : PuttrTvSelectTaken;
    if (!down) return YES;
    NSString *typed = nil;
    if (usage >= 4 && usage <= 29) typed = [NSString stringWithFormat:@"%c", (char)('a' + (usage - 4))];
    else if (usage >= 30 && usage <= 38) typed = [NSString stringWithFormat:@"%c", (char)('1' + (usage - 30))];
    else if (usage == 39) typed = @"0";
    else if (usage == 44) typed = @" ";
    else if (usage == 45) typed = @"-";
    else if (usage == 55) typed = @".";
    if (typed != nil) { [field insertText:typed]; [field sendActionsForControlEvents:UIControlEventEditingChanged]; }
    else if (usage == 42) { [field deleteBackward]; [field sendActionsForControlEvents:UIControlEventEditingChanged]; }
    return YES;
}

static NSString *RemoteButton(UIPress *press)
{
    switch (press.type)
    {
        case UIPressTypeLeftArrow: return @"left";
        case UIPressTypeRightArrow: return @"right";
        case UIPressTypeUpArrow: return @"up";
        case UIPressTypeDownArrow: return @"down";
        case UIPressTypeSelect: return @"ok";
        case UIPressTypeMenu: return @"back";
        default: return nil;
    }
}

static void SendEvent(id app, SEL sel, UIEvent *event)
{
    if (event.type == UIEventTypePresses && [event isKindOfClass:UIPressesEvent.class])
    {
        for (UIPress *press in ((UIPressesEvent *)event).allPresses)
        {
            if (TvKeyboardField() != nil)
            {
                // The Return that was taken as a Select also comes as a press of its own (type 202): not UIKit's either.
                if (PuttrTvSelectTaken && (press.type == 202 || press.type == UIPressTypeSelect || (press.key != nil && (press.key.keyCode == 40 || press.key.keyCode == 88)))) return;
                continue;   // the TV's keyboard is up: these presses are its own
            }
            if (press.key != nil)
            {
                if (press.phase == UIPressPhaseBegan) SayKey(press.key.keyCode, YES);
                else if (press.phase == UIPressPhaseEnded || press.phase == UIPressPhaseCancelled) SayKey(press.key.keyCode, NO);
                continue;
            }
            NSString *button = press.phase == UIPressPhaseBegan ? RemoteButton(press) : nil;
            if (button != nil) Say(button);
        }
    }
    else if ([NSStringFromClass(event.class) isEqualToString:@"UIPhysicalKeyboardEvent"])
    {
        // No public face in the simulator's UIKit: the key and its direction are read by name.
        // (Asked for first: a UIKit without them leaves the key alone instead of throwing.)
        if ([event respondsToSelector:NSSelectorFromString(@"_isKeyDown")] && [event respondsToSelector:NSSelectorFromString(@"_keyCode")])
        {
            long usage = [[event valueForKey:@"_keyCode"] longValue];
            BOOL down = [[event valueForKey:@"_isKeyDown"] boolValue];
            if (TvKeyboardField() != nil)
            {
                BOOL taken = TypeOnTvKeyboard(usage, down);
                if (usage == 40 || usage == 88)
                {
                    if (down) PuttrTvSelectTaken = taken;
                    if (taken) return;   // not passed on: UIKit would press Done with it
                }
            }
            else SayKey(usage, down);
        }
    }
    sendEventWas(app, sel, event);
}
#endif

void PuttrTvPresses_Start(const char *name)
{
#if TARGET_OS_SIMULATOR
    if (target != nil || name == NULL) return;
    target = [NSString stringWithUTF8String:name];
    Method m = class_getInstanceMethod(UIApplication.class, @selector(sendEvent:));
    sendEventWas = (void (*)(id, SEL, UIEvent *))method_setImplementation(m, (IMP)SendEvent);
#endif
}
