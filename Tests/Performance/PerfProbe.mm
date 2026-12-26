#import <UIKit/UIKit.h>
#import <mach/mach.h>
#import <os/proc.h>
#import "UI/UnityScene.h"

extern "C" int PP_Thermal(void) { return (int)NSProcessInfo.processInfo.thermalState; }
extern "C" int PP_LowPower(void) { return NSProcessInfo.processInfo.lowPowerModeEnabled ? 1 : 0; }
extern "C" double PP_Memory(void)
{
    task_vm_info_data_t i; mach_msg_type_number_t c = TASK_VM_INFO_COUNT;
    return task_info(mach_task_self(), TASK_VM_INFO, (task_info_t)&i, &c) == KERN_SUCCESS ? i.phys_footprint / 1048576.0 : 0;
}
extern "C" double PP_Free(void) { if (@available(iOS 13.0, *)) return os_proc_available_memory() / 1048576.0; return 0; }

// Unity 6000.3.10f1 drops the link an app is opened with (fixed in 6000.3.12f1), so it is kept here until the game asks.
static char* keptLink = NULL;
static void KeepLink(NSSet<UIOpenURLContext*>* contexts)
{
    for (UIOpenURLContext* c in contexts)
    {
        free(keptLink);
        keptLink = strdup(c.URL.absoluteString.UTF8String);
    }
}
extern "C" char* PP_Link(void) { char* l = keptLink; keptLink = NULL; return l; }

@interface UnityScene (PerfLink)
@end
@implementation UnityScene (PerfLink)
- (void)scene:(UIScene*)scene willConnectToSession:(UISceneSession*)session options:(UISceneConnectionOptions*)options { KeepLink(options.URLContexts); }
- (void)scene:(UIScene*)scene openURLContexts:(NSSet<UIOpenURLContext*>*)contexts { KeepLink(contexts); }
@end
