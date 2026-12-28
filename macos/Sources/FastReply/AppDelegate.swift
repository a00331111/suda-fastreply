import AppKit

final class AppDelegate: NSObject, NSApplicationDelegate {

    private var main: MainWindowController?
    private var statusItem: NSStatusItem?
    private var libraryMenu = NSMenu()
    private var pinItem: NSMenuItem?

    func applicationDidFinishLaunching(_ notification: Notification) {
        AppPaths.prepare()
        NSApp.setActivationPolicy(.accessory)

        let controller = MainWindowController()
        main = controller

        buildStatusItem()
        refreshMenuStates()

        HotKeyCenter.shared.register { [weak self] in
            self?.main?.togglePanel()
        }

        controller.showPanel()
    }

    func applicationWillTerminate(_ notification: Notification) {
        HotKeyCenter.shared.unregister()
    }

    // MARK: - 状态栏

    private func buildStatusItem() {
        let item = NSStatusBar.system.statusItem(withLength: NSStatusItem.variableLength)
        if let button = item.button {
            let image = NSImage(systemSymbolName: "bolt.horizontal.circle.fill",
                                accessibilityDescription: "速答")
            image?.isTemplate = true
            button.image = image
            button.toolTip = "速答 FastReply（⌥X 呼出）"
        }

        let menu = NSMenu()

        let toggleItem = NSMenuItem(title: "显示 / 隐藏速答", action: #selector(togglePanel), keyEquivalent: "x")
        toggleItem.keyEquivalentModifierMask = [.option]
        toggleItem.target = self
        menu.addItem(toggleItem)

        menu.addItem(NSMenuItem.separator())

        let pin = NSMenuItem(title: "窗口置顶", action: #selector(togglePin), keyEquivalent: "")
        pin.target = self
        menu.addItem(pin)
        pinItem = pin

        let libraryItem = NSMenuItem(title: "话术库", action: nil, keyEquivalent: "")
        libraryItem.submenu = libraryMenu
        menu.addItem(libraryItem)

        let openItem = NSMenuItem(title: "打开话术库目录", action: #selector(openLibraries), keyEquivalent: "")
        openItem.target = self
        menu.addItem(openItem)

        let reloadItem = NSMenuItem(title: "重新载入话术库", action: #selector(reloadLibraries), keyEquivalent: "r")
        reloadItem.keyEquivalentModifierMask = [.command]
        reloadItem.target = self
        menu.addItem(reloadItem)

        menu.addItem(NSMenuItem.separator())

        let quitItem = NSMenuItem(title: "退出速答", action: #selector(quit), keyEquivalent: "q")
        quitItem.target = self
        menu.addItem(quitItem)

        item.menu = menu
        statusItem = item
    }

    func refreshMenuStates() {
        let store = LibraryStore.shared
        pinItem?.state = (main?.isAlwaysOnTop ?? false) ? .on : .off

        libraryMenu.removeAllItems()

        let collectionItem = NSMenuItem(title: LibraryStore.collectionName,
                                        action: #selector(selectLibrary(_:)),
                                        keyEquivalent: "")
        collectionItem.target = self
        collectionItem.representedObject = LibraryStore.collectionName
        collectionItem.state = store.isCollection ? .on : .off
        libraryMenu.addItem(collectionItem)

        for path in store.files {
            let menuItem = NSMenuItem(title: LibraryStore.displayName(path),
                                      action: #selector(selectLibrary(_:)),
                                      keyEquivalent: "")
            menuItem.target = self
            menuItem.representedObject = path
            menuItem.state = (!store.isCollection && store.currentLibrary == path) ? .on : .off
            libraryMenu.addItem(menuItem)
        }
    }

    // MARK: - 动作

    @objc private func togglePanel() {
        main?.togglePanel()
    }

    @objc private func togglePin() {
        guard let main = main else { return }
        main.setAlwaysOnTop(!main.isAlwaysOnTop)
        refreshMenuStates()
    }

    @objc private func selectLibrary(_ sender: NSMenuItem) {
        guard let path = sender.representedObject as? String else { return }
        main?.switchLibrary(path)
        refreshMenuStates()
        main?.showPanel()
    }

    @objc private func openLibraries() {
        NSWorkspace.shared.open(AppPaths.libraries)
    }

    @objc private func reloadLibraries() {
        main?.showPanel()
        refreshMenuStates()
    }

    @objc private func quit() {
        NSApp.terminate(nil)
    }
}