import AppKit
import Carbon.HIToolbox

/// 全局热键：Carbon RegisterEventHotKey，默认 Option+X
final class HotKeyCenter {
    static let shared = HotKeyCenter()

    private var hotKeyRef: EventHotKeyRef?
    private var eventHandler: EventHandlerRef?
    private var handler: (() -> Void)?

    private init() {}

    /// 注册热键；keyCode 使用 Carbon 虚拟键码
    @discardableResult
    func register(keyCode: UInt32 = UInt32(kVK_ANSI_X),
                  modifiers: UInt32 = UInt32(optionKey),
                  action: @escaping () -> Void) -> Bool {
        unregister()
        handler = action

        var eventType = EventTypeSpec(eventClass: OSType(kEventClassKeyboard),
                                      eventKind: UInt32(kEventHotKeyPressed))
        let selfPtr = Unmanaged.passUnretained(self).toOpaque()

        let installStatus = InstallEventHandler(GetApplicationEventTarget(),
                                                { _, _, userData -> OSStatus in
            guard let userData = userData else { return OSStatus(eventNotHandledErr) }
            let center = Unmanaged<HotKeyCenter>.fromOpaque(userData).takeUnretainedValue()
            center.fire()
            return noErr
        }, 1, &eventType, selfPtr, &eventHandler)

        guard installStatus == noErr else { return false }

        let hotKeyID = EventHotKeyID(signature: OSType(0x46524B59), id: 1) // 'FRKY'
        let registerStatus = RegisterEventHotKey(keyCode, modifiers, hotKeyID,
                                                 GetApplicationEventTarget(), 0, &hotKeyRef)
        if registerStatus != noErr {
            if let ref = eventHandler {
                RemoveEventHandler(ref)
                eventHandler = nil
            }
            return false
        }
        return true
    }

    func unregister() {
        if let ref = hotKeyRef {
            UnregisterEventHotKey(ref)
            hotKeyRef = nil
        }
        if let ref = eventHandler {
            RemoveEventHandler(ref)
            eventHandler = nil
        }
    }

    private func fire() {
        handler?()
    }
}