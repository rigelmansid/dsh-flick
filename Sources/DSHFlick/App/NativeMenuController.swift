import AppKit
import os
import SwiftUI

/// Lightweight menu bar surface used when DSH launches the app as a managed
/// sidecar (`--managed --native-menu`).
///
/// It deliberately does not embed the DSH web UI: the main window already owns
/// the conversation surface. This controller owns the status item, the compact
/// native panel, recent-session data from the DSH plugin, and the actions that
/// are forwarded to the DSH page through the plugin bridge.
final class NativeMenuController: NSObject, DSHFlickUI {
    private static let logger = Logger(subsystem: "com.rigelmansid.dshflick", category: "native-menu")
    private static let debugEnabled = CommandLine.arguments.contains("--show-native-panel")
        || CommandLine.arguments.contains("--debug-ui")

    private static func debug(_ message: @autoclosure () -> String) {
        guard debugEnabled else { return }
        let line = "[NativeMenu \(Date().timeIntervalSince1970)] \(message())\n"
        FileHandle.standardError.write(Data(line.utf8))
    }

    // MARK: - DSHFlickUI

    var onPanelWillShow: (() -> Void)?
    var onReconnect: (() -> Void)?
    var onOpenDesktop: (() -> Void)?

    // MARK: - State

    private let managed: Bool
    private let model = NativePanelModel()
    private let statusItem: NSStatusItem
    private let panel: NSPanel = {
        let panel = NativeFloatingPanel(
            contentRect: NSRect(x: 0, y: 0, width: 344, height: 430),
            styleMask: [.borderless, .nonactivatingPanel],
            backing: .buffered,
            defer: false
        )
        panel.isFloatingPanel = true
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary, .ignoresCycle]
        panel.hidesOnDeactivate = false
        panel.isReleasedWhenClosed = false
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = true
        panel.animationBehavior = .utilityWindow
        return panel
    }()
    private var hostingView: FirstMouseHostingView<NativePanelView>!

    private var hotKey: GlobalHotKey?
    private var escapeKeyMonitor: Any?
    private var contextMenu: NSMenu?
    private var lastPanelCloseDate = Date.distantPast
    private var bridgeGeneration = 0
    private var approvalsGeneration = 0
    private var approvalsInFlight = false
    private var approvalTimer: Timer?
    private var approvalResolutionTimer: Timer?
    private var approvalDecisions: [String: NativeApprovalDecision] = [:]
    private var approvalNoticeToken = UUID()
    private var badgeView: ApprovalBadgeView?
    private var lastAutoOpenedApprovalIDs: Set<String> = []
    private var panelDismissToken = UUID()
    private var panelHoverTimer: Timer?
    private var isPointerInsidePanel = false
    private static let panelDismissDelay: TimeInterval = 1

    // MARK: - Lifecycle

    init(managed: Bool) {
        self.managed = managed
        statusItem = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        super.init()

        model.isManaged = managed
        configureStatusItem()
        configurePanel()
        configureGlobalHotKey()
        configureEscapeKeyMonitor()
        startApprovalPolling()
        render(.connecting)
        Self.debug("init: managed=\(managed) statusVisible=\(statusItem.isVisible) button=\(statusItem.button != nil) image=\(statusItem.button?.image != nil) window=\(String(describing: statusItem.button?.window))")

        if CommandLine.arguments.contains("--show-native-panel") {
            DispatchQueue.main.asyncAfter(deadline: .now() + 2.0) { [weak self] in
                self?.togglePanelOnMain()
            }
        }
    }

    deinit {
        approvalTimer?.invalidate()
        approvalResolutionTimer?.invalidate()
        panelHoverTimer?.invalidate()
        if let escapeKeyMonitor {
            NSEvent.removeMonitor(escapeKeyMonitor)
        }
    }

    // MARK: - Status item

    private func configureStatusItem() {
        guard let button = statusItem.button else { return }
        button.image = BundleArtwork.statusBarIcon() ?? BundleArtwork.symbol(
            name: "bubble.left.and.text.bubble.right",
            pointSize: 15
        )
        button.imagePosition = .imageOnly
        button.appearsDisabled = false
        button.toolTip = "DeepSeek Harness"
        button.target = self
        button.action = #selector(statusItemClicked(_:))
        button.sendAction(on: [.leftMouseUp, .rightMouseUp])

        let badge = ApprovalBadgeView()
        badge.translatesAutoresizingMaskIntoConstraints = false
        button.addSubview(badge)
        NSLayoutConstraint.activate([
            badge.widthAnchor.constraint(equalToConstant: 11),
            badge.heightAnchor.constraint(equalToConstant: 11),
            badge.trailingAnchor.constraint(equalTo: button.trailingAnchor, constant: 1),
            badge.topAnchor.constraint(equalTo: button.topAnchor, constant: 1),
        ])
        badgeView = badge
    }

    @objc private func statusItemClicked(_ sender: NSStatusBarButton) {
        let event = NSApp.currentEvent
        let isRightClick = event?.type == .rightMouseUp
            || (event?.modifierFlags.contains(.control) ?? false)
        if isRightClick {
            showContextMenu()
        } else {
            togglePanelOnMain()
        }
    }

    // MARK: - Panel

    private func configurePanel() {
        let root = NativePanelView(
            model: model,
            onOpenDesktop: { [weak self] in self?.openDesktop() },
            onNewSession: { [weak self] in self?.newSession() },
            onOpenRecent: { [weak self] id in self?.openRecent(id) },
            onApprovalAnswer: { [weak self] approval, decision in
                self?.answerApproval(approval, decision: decision)
            },
            onApprovalDetails: { [weak self] approval in
                self?.openApprovalDetails(approval)
            },
            onReconnect: { [weak self] in self?.reconnect() },
            onAbout: { [weak self] in self?.showAbout() },
            onHide: { [weak self] in self?.hideIcon() }
        )

        let hosting = FirstMouseHostingView(rootView: root)
        hosting.autoresizingMask = [.width, .height]

        let background = NSVisualEffectView(frame: NSRect(x: 0, y: 0, width: 344, height: 430))
        background.material = .popover
        background.blendingMode = .behindWindow
        background.state = .active
        background.wantsLayer = true
        background.layer?.cornerRadius = 12
        background.layer?.masksToBounds = true
        background.addSubview(hosting)
        hosting.frame = background.bounds

        panel.contentView = background
        hostingView = hosting
    }

    func togglePanel() {
        DispatchQueue.main.async { [weak self] in
            self?.togglePanelOnMain()
        }
    }

    func hidePanel() {
        DispatchQueue.main.async { [weak self] in
            self?.closePanel()
        }
    }

    private func togglePanelOnMain() {
        if panel.isVisible {
            closePanel()
            return
        }
        if Date().timeIntervalSince(lastPanelCloseDate) < 0.25 {
            return
        }
        showPanel()
    }

    /// Show the panel without activating the app.
    ///
    /// The panel is a non-activating, non-key `NSPanel`: the current app and
    /// its keyboard focus stay exactly where they were. `FirstMouseHostingView`
    /// lets the first click reach the SwiftUI buttons anyway.
    private func showPanel(anchorAtMouse: Bool = true) {
        guard !panel.isVisible, statusItem.button != nil else {
            Self.debug("showPanel: skipped visible=\(panel.isVisible) button=\(statusItem.button != nil)")
            return
        }
        updatePanelSize()
        onPanelWillShow?()
        refreshBridge()
        refreshApprovals()

        guard let anchor = panelAnchorRect(anchorAtMouse: anchorAtMouse) else { return }
        Self.debug("showPanel: anchor=\(anchor)")
        positionPanel(anchoredTo: anchor)
        panel.alphaValue = 1
        panel.orderFrontRegardless()
        Self.debug("showPanel: after show visible=\(panel.isVisible) window=\(String(describing: panel))")
        startPanelHoverTracking()
        // A panel opened just to look should not stay on screen forever. The
        // check below is paused while the pointer is over the panel, and leaves
        // it open when an approval is pending or arrives during the grace period.
        schedulePanelDismissCheck()
    }

    private func closePanel() {
        stopPanelHoverTracking()
        guard panel.isVisible else { return }
        panel.orderOut(nil)
        lastPanelCloseDate = Date()
        panelDismissToken = UUID()
        Self.debug("closePanel")
    }

    /// Give the panel one second after opening or answering a decision so the
    /// result is readable. If anything is still pending then, keep it there;
    /// the next click starts a new one-second grace period. Otherwise close it.
    private func schedulePanelDismissCheck() {
        let token = UUID()
        panelDismissToken = token
        if panelContainsPointer() {
            isPointerInsidePanel = true
            Self.debug("dismiss: paused; pointer inside panel")
            return
        }
        isPointerInsidePanel = false
        DispatchQueue.main.asyncAfter(deadline: .now() + Self.panelDismissDelay) { [weak self] in
            guard let self, self.panelDismissToken == token, self.panel.isVisible else { return }
            if self.panelContainsPointer() {
                self.isPointerInsidePanel = true
                self.panelDismissToken = UUID()
                Self.debug("dismiss: paused at deadline; pointer inside panel")
                return
            }
            self.closePanelIfIdle()
        }
    }

    /// Keep the auto-dismiss countdown suspended while the pointer is over the
    /// panel. When it leaves and nothing is waiting for an answer, close it
    /// straight away instead of making the user wait out another countdown.
    private func startPanelHoverTracking() {
        panelHoverTimer?.invalidate()
        let timer = Timer(timeInterval: 0.1, repeats: true) { [weak self] _ in
            self?.refreshPanelHoverState()
        }
        RunLoop.main.add(timer, forMode: .common)
        panelHoverTimer = timer
    }

    private func stopPanelHoverTracking() {
        panelHoverTimer?.invalidate()
        panelHoverTimer = nil
        isPointerInsidePanel = false
    }

    private func refreshPanelHoverState() {
        guard panel.isVisible else {
            stopPanelHoverTracking()
            return
        }
        let inside = panelContainsPointer()
        guard inside != isPointerInsidePanel else { return }
        isPointerInsidePanel = inside
        if inside {
            panelDismissToken = UUID()
            Self.debug("hover: pointer entered panel; auto-dismiss paused")
        } else {
            Self.debug("hover: pointer left panel; close if idle")
            closePanelIfIdle()
        }
    }

    private func panelContainsPointer() -> Bool {
        panel.frame.contains(NSEvent.mouseLocation)
    }

    /// Pending approvals keep the panel on screen until the user decides.
    /// Otherwise there is nothing left to interact with, so close immediately.
    private func closePanelIfIdle() {
        guard model.pendingApprovals.isEmpty && model.answeringApprovalIDs.isEmpty else { return }
        closePanel()
    }

    /// Screen rectangle the panel should hang below.
    ///
    /// `NSStatusItem.button`'s window is remote-hosted on recent macOS releases,
    /// so its coordinates are unreliable on multi-display setups. A menu-bar
    /// click is anchored at the mouse; an approval-triggered panel stays under
    /// the status item instead of following the pointer.
    private func panelAnchorRect(anchorAtMouse: Bool) -> NSRect? {
        let screens = NSScreen.screens
        let mouse = NSEvent.mouseLocation
        if anchorAtMouse,
           let screen = screens.first(where: { NSMouseInRect(mouse, $0.frame, false) }),
           mouse.y >= screen.visibleFrame.maxY - 2 {
            return NSRect(x: mouse.x - 11, y: mouse.y - 1, width: 22, height: 1)
        }

        if let button = statusItem.button, let window = button.window {
            let screenRect = window.convertToScreen(
                button.convert(button.bounds, to: nil)
            )
            if screenRect.width > 0,
               let screen = screens.first(where: { $0.frame.intersects(screenRect) }),
               screen.frame.contains(NSPoint(x: screenRect.midX, y: screenRect.midY)) {
                return screenRect
            }
        }

        let mouseScreen = screens.first(where: { $0.frame.contains(mouse) })
        guard let targetScreen = mouseScreen ?? NSScreen.main else { return nil }
        let menuBarHeight = max(targetScreen.frame.maxY - targetScreen.visibleFrame.maxY, 24)
        return NSRect(
            x: targetScreen.frame.maxX - 120,
            y: targetScreen.frame.maxY - menuBarHeight,
            width: 22,
            height: menuBarHeight
        )
    }

    private func positionPanel(anchoredTo anchor: NSRect) {
        let screens = NSScreen.screens
        guard let screen = screens.first(where: { $0.frame.intersects(anchor) }) ?? NSScreen.main
        else { return }
        let visible = screen.visibleFrame
        let width: CGFloat = 344
        let height = model.panelHeight
        let margin: CGFloat = 8
        let minX = visible.minX + margin
        let maxX = max(minX, visible.maxX - width - margin)
        let x = min(max(anchor.midX - width / 2, minX), maxX)
        let top = min(anchor.minY - 6, visible.maxY)
        let size = NSSize(width: width, height: height)
        panel.setFrame(
            NSRect(x: x, y: top - height, width: width, height: height),
            display: true
        )
        hostingView.frame = NSRect(origin: .zero, size: size)
        panel.invalidateShadow()
    }

    // MARK: - Keyboard

    private func configureEscapeKeyMonitor() {
        escapeKeyMonitor = NSEvent.addLocalMonitorForEvents(matching: .keyDown) { [weak self] event in
            guard let self, event.keyCode == 53, self.panel.isVisible else { return event }
            self.closePanel()
            return nil
        }
    }

    private func configureGlobalHotKey() {
        let modifiers = GlobalHotKey.commandModifier | GlobalHotKey.optionModifier
        hotKey = GlobalHotKey(keyCode: GlobalHotKey.keyCodeD, modifiers: modifiers) { [weak self] in
            DispatchQueue.main.async {
                self?.togglePanelOnMain()
            }
        }
        if hotKey == nil {
            Self.logger.error("could not register the global hot key ⌥⌘D")
        }
    }

    // MARK: - DSHFlickUI state

    func setState(_ state: DSHAppState) {
        DispatchQueue.main.async { [weak self] in
            self?.render(state)
        }
    }

    private func render(_ newState: DSHAppState) {
        model.state = newState
        Self.debug("render: \(newState)")
        if case .connected = newState {
            refreshBridge()
            refreshApprovals()
        } else {
            approvalsGeneration += 1
            model.pendingApprovals = []
            model.answeringApprovalIDs = []
            approvalDecisions.removeAll()
            approvalResolutionTimer?.invalidate()
            approvalResolutionTimer = nil
            approvalNoticeToken = UUID()
            model.approvalNotice = nil
            updateApprovalBadge()
            updatePanelSize()
        }
        updateStatusTooltip()
    }

    /// Update the status-item tooltip with connection state plus pending count.
    private func updateStatusTooltip() {
        guard let button = statusItem.button else { return }
        let base: String
        switch model.state {
        case .connecting:
            button.appearsDisabled = false
            base = NativeL10n.tooltipConnecting
        case .connected(let connection):
            button.appearsDisabled = false
            base = NativeL10n.tooltipConnected(port: connection.port)
        case .offline(let error):
            button.appearsDisabled = true
            base = NativeL10n.tooltipOffline(error.errorDescription ?? NativeL10n.offline)
        }
        let count = model.pendingApprovals.count
        button.toolTip = count > 0 ? base + " " + NativeL10n.pendingApprovalsTooltip(count) : base
    }

    // MARK: - Bridge data

    /// Fetch bridge status and recent sessions for the current connection.
    private func refreshBridge() {
        guard let connection = model.connection else {
            bridgeGeneration += 1
            model.bridgeReady = false
            model.recentSessions = []
            model.loadingRecent = false
            return
        }

        bridgeGeneration += 1
        let generation = bridgeGeneration
        model.loadingRecent = true

        let api = BridgeAPI(connection: connection)
        Task {
            do {
                let ping = try await api.ping()
                let items = ping.ok ? try await api.recent(limit: 5) : []
                let sessions = items.map { item in
                    NativeRecentSession(
                        id: item.id,
                        title: Self.displayTitle(item.title),
                        detail: item.detail,
                        createdAt: Self.date(from: item.createdAt)
                    )
                }
                await MainActor.run {
                    guard generation == self.bridgeGeneration else { return }
                    self.model.bridgeReady = ping.ok
                    self.model.recentSessions = sessions
                    self.model.loadingRecent = false
                    if ping.ok {
                        self.refreshApprovals()
                    }
                }
            } catch {
                await MainActor.run {
                    guard generation == self.bridgeGeneration else { return }
                    self.model.bridgeReady = false
                    self.model.recentSessions = []
                    self.model.loadingRecent = false
                }
            }
        }
    }

    private static func displayTitle(_ title: String?) -> String {
        guard let title, !title.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty else {
            return NativeL10n.untitledSession
        }
        return title
    }

    private static func date(from value: Double?) -> Date? {
        guard let value else { return nil }
        // DSH headers use millisecond epoch; accept seconds too.
        let seconds = value > 10_000_000_000 ? value / 1000 : value
        return Date(timeIntervalSince1970: seconds)
    }

    // MARK: - Approvals

    private func startApprovalPolling() {
        approvalTimer?.invalidate()
        let timer = Timer(timeInterval: 1.2, repeats: true) { [weak self] _ in
            self?.refreshApprovals()
        }
        RunLoop.main.add(timer, forMode: .common)
        approvalTimer = timer
    }

    private func refreshApprovals() {
        guard let connection = model.connection, model.bridgeReady, !approvalsInFlight else {
            return
        }
        approvalsInFlight = true
        approvalsGeneration += 1
        let generation = approvalsGeneration
        let port = connection.port

        Task {
            do {
                let result = try await BridgeAPI(connection: connection).approvals()
                await MainActor.run {
                    guard generation == self.approvalsGeneration,
                          self.model.connection?.port == port
                    else {
                        self.approvalsInFlight = false
                        return
                    }
                    self.approvalsInFlight = false
                    self.applyApprovals(result.items, autoOpen: result.autoOpen)
                }
            } catch {
                await MainActor.run {
                    self.approvalsInFlight = false
                }
            }
        }
    }

    private func applyApprovals(_ items: [BridgeApprovalItem], autoOpen: Bool) {
        let mapped = items.map(NativePendingApproval.init)
        let allIDs = Set(mapped.map(\.id))
        let visible = mapped.filter { !model.answeringApprovalIDs.contains($0.id) }
        let visibleIDs = Set(visible.map(\.id))
        let previousIDs = Set(model.pendingApprovals.map(\.id))
        let newIDs = visibleIDs.subtracting(previousIDs)
        Self.debug("apply: all=\(allIDs.count) answering=\(model.answeringApprovalIDs.count) pendingBefore=\(previousIDs.count)")

        // An optimistic answer hides its card immediately. Only when the
        // bridge no longer lists that approval do we report the confirmed
        // result to the user.
        let finishedIDs = model.answeringApprovalIDs.subtracting(allIDs)
        if !finishedIDs.isEmpty {
            Self.debug("apply: finished=\(finishedIDs.count) decisions=\(approvalDecisions.count)")
            model.answeringApprovalIDs.subtract(finishedIDs)
            for id in finishedIDs {
                guard let decision = approvalDecisions.removeValue(forKey: id) else { continue }
                if model.answeringApprovalIDs.isEmpty {
                    showApprovalNotice(
                        .success,
                        decision == .allow ? NativeL10n.approvalAllowed : NativeL10n.approvalRejected,
                        autoHide: 2.5
                    )
                    schedulePanelDismissCheck()
                }
            }
        }

        model.pendingApprovals = visible
        model.autoOpenApprovals = autoOpen
        model.answeringApprovalIDs.formIntersection(allIDs)
        updateApprovalBadge()
        updatePanelSize()

        if mapped.isEmpty {
            lastAutoOpenedApprovalIDs.removeAll()
        }

        guard autoOpen,
              !newIDs.isEmpty,
              !panel.isVisible,
              !newIDs.isSubset(of: lastAutoOpenedApprovalIDs),
              !DSHDesktop.hasVisibleWindow
        else { return }

        lastAutoOpenedApprovalIDs.formUnion(visibleIDs)
        // Approval pop-ups must not steal focus from the app the user is
        // working in; the non-key panel still accepts the first click.
        showPanel(anchorAtMouse: false)
    }

    private func updateApprovalBadge() {
        badgeView?.count = model.pendingApprovals.count
        updateStatusTooltip()
    }

    private func updatePanelSize() {
        let size = NSSize(width: 344, height: model.panelHeight)
        hostingView.frame = NSRect(origin: .zero, size: size)
        guard panel.isVisible else { return }
        let frame = panel.frame
        guard abs(frame.height - size.height) > 0.5 else { return }
        // The panel hangs from the menu bar, so keep its top edge fixed when
        // approval cards or notices grow and shrink it.
        panel.setFrame(
            NSRect(x: frame.minX, y: frame.maxY - size.height, width: size.width, height: size.height),
            display: true
        )
        panel.invalidateShadow()
    }

    private func answerApproval(_ approval: NativePendingApproval, decision: NativeApprovalDecision) {
        guard !model.answeringApprovalIDs.contains(approval.id) else { return }
        guard let connection = model.connection, model.bridgeReady else {
            showBridgeUnavailableAlert()
            return
        }

        // Give the click an immediate, visible result. The remainder of the
        // round trip (page poll -> PendingApproval.answer -> ack) runs behind
        // the notice and is confirmed by the fast bridge refresh below.
        model.answeringApprovalIDs.insert(approval.id)
        approvalDecisions[approval.id] = decision
        model.pendingApprovals.removeAll { $0.id == approval.id }
        showApprovalNotice(
            .progress,
            decision == .allow ? NativeL10n.approvalAllowing : NativeL10n.approvalRejecting
        )
        startApprovalResolutionPolling()
        Self.debug("answer: sent queued request id=\(approval.id)")
        schedulePanelDismissCheck()

        let decisionValue = decision == .allow ? "allowed-once" : "rejected"
        Task {
            do {
                try await BridgeAPI(connection: connection).answerApproval(
                    key: approval.approvalKey,
                    decision: decisionValue,
                    clientId: approval.clientId
                )
                Self.debug("answer: HTTP accepted id=\(approval.id)")
            } catch {
                await MainActor.run {
                    Self.debug("answer: HTTP failed id=\(approval.id) \(error.localizedDescription)")
                    self.model.answeringApprovalIDs.remove(approval.id)
                    self.approvalDecisions.removeValue(forKey: approval.id)
                    if let apiError = error as? BridgeAPIError, case .http(409) = apiError {
                        self.showApprovalNotice(.progress, NativeL10n.approvalStale, autoHide: 2.5)
                    } else {
                        self.showApprovalNotice(.error, NativeL10n.approvalSubmitFailed, autoHide: 4)
                    }
                    self.refreshApprovals()
                }
            }
        }
    }

    /// Poll faster while an optimistic answer waits for the page to confirm it.
    private func startApprovalResolutionPolling() {
        approvalResolutionTimer?.invalidate()
        let startedAt = Date()
        let timer = Timer(timeInterval: 0.15, repeats: true) { [weak self] timer in
            guard let self else {
                timer.invalidate()
                return
            }
            if self.model.answeringApprovalIDs.isEmpty || Date().timeIntervalSince(startedAt) > 4 {
                Self.debug("resolution: stop answering=\(self.model.answeringApprovalIDs.count)")
                timer.invalidate()
                if self.approvalResolutionTimer === timer {
                    self.approvalResolutionTimer = nil
                }
                if !self.model.answeringApprovalIDs.isEmpty {
                    // No confirmation arrived: put the card back in line with
                    // the bridge state instead of pretending it succeeded.
                    self.model.answeringApprovalIDs.removeAll()
                    self.approvalDecisions.removeAll()
                    self.showApprovalNotice(.error, NativeL10n.approvalUnconfirmed, autoHide: 4)
                    self.refreshApprovals()
                    self.schedulePanelDismissCheck()
                }
                return
            }
            Self.debug("resolution: tick answering=\(self.model.answeringApprovalIDs.count)")
            self.refreshApprovals()
        }
        RunLoop.main.add(timer, forMode: .common)
        approvalResolutionTimer = timer
    }

    private func showApprovalNotice(
        _ kind: NativeApprovalNoticeKind,
        _ message: String,
        autoHide: TimeInterval? = nil
    ) {
        approvalNoticeToken = UUID()
        let token = approvalNoticeToken
        Self.debug("notice: kind=\(kind) \(message)")
        model.approvalNotice = NativeApprovalNotice(kind: kind, message: message)
        updatePanelSize()
        guard let autoHide else { return }
        DispatchQueue.main.asyncAfter(deadline: .now() + autoHide) { [weak self] in
            guard let self, self.approvalNoticeToken == token else { return }
            self.model.approvalNotice = nil
            self.updatePanelSize()
        }
    }

    private func openApprovalDetails(_ approval: NativePendingApproval) {
        openRecent(approval.sessionId)
    }

    // MARK: - Actions

    private func openDesktop() {
        if DSHDesktop.isRunning {
            _ = DSHDesktop.activateOrLaunch()
        } else {
            onOpenDesktop?()
        }
        closePanel()
    }

    private func newSession() {
        DSHDesktop.activateOrLaunch()
        guard let connection = model.connection, model.bridgeReady else {
            showBridgeUnavailableAlert()
            return
        }
        Task {
            do {
                try await BridgeAPI(connection: connection).send(action: "new-session")
                await MainActor.run {
                    self.closePanel()
                }
            } catch {
                await MainActor.run {
                    self.showError(error.localizedDescription)
                }
            }
        }
    }

    private func openRecent(_ sessionId: String) {
        DSHDesktop.activateOrLaunch()
        guard let connection = model.connection, model.bridgeReady else {
            showBridgeUnavailableAlert()
            return
        }
        Task {
            do {
                try await BridgeAPI(connection: connection).send(
                    action: "open-session",
                    sessionId: sessionId
                )
                await MainActor.run {
                    self.closePanel()
                }
            } catch {
                await MainActor.run {
                    self.showError(error.localizedDescription)
                }
            }
        }
    }

    private func reconnect() {
        onReconnect?()
        refreshBridge()
        refreshApprovals()
        if !panel.isVisible {
            showPanel()
        }
    }

    private func hideIcon() {
        // Exit 0 tells the DSH plugin this was a deliberate user action, so it
        // does not respawn the icon during this DSH run.
        NSApp.terminate(nil)
    }

    private func showBridgeUnavailableAlert() {
        let alert = NSAlert()
        alert.messageText = NativeL10n.bridgeNotReadyTitle
        alert.informativeText = NativeL10n.bridgeNotReadyBody
        alert.alertStyle = .warning
        alert.addButton(withTitle: NativeL10n.ok)
        NSApp.activate(ignoringOtherApps: true)
        alert.runModal()
    }

    private func showError(_ detail: String) {
        let alert = NSAlert()
        alert.messageText = NativeL10n.actionFailedTitle
        alert.informativeText = detail
        alert.alertStyle = .warning
        alert.addButton(withTitle: NativeL10n.ok)
        NSApp.activate(ignoringOtherApps: true)
        alert.runModal()
    }

    private func showAbout() {
        let alert = NSAlert()
        alert.messageText = "DSH Flick \(model.version)"
        alert.informativeText = String(
            format: NativeL10n.aboutBody,
            managed ? NativeL10n.modePlugin : NativeL10n.modeStandalone,
            model.statusLabel,
            model.statusDetail,
            model.bridgeReady ? NativeL10n.bridgeConnected : NativeL10n.bridgeDisconnected
        )
        alert.alertStyle = .informational
        alert.addButton(withTitle: NativeL10n.ok)
        if let icon = NSApp.applicationIconImage {
            alert.icon = icon
        }
        NSApp.activate(ignoringOtherApps: true)
        alert.runModal()
    }

    // MARK: - Context menu

    @objc private func showContextMenu() {
        guard let button = statusItem.button else { return }
        if panel.isVisible {
            closePanel()
        }
        let menu = buildContextMenu()
        contextMenu = menu
        statusItem.menu = menu
        button.performClick(nil)
        statusItem.menu = nil
        contextMenu = nil
    }

    private func buildContextMenu() -> NSMenu {
        let menu = NSMenu()

        let openItem = NSMenuItem(
            title: NativeL10n.openMainWindow,
            action: #selector(menuOpenDesktop),
            keyEquivalent: ""
        )
        openItem.target = self
        menu.addItem(openItem)

        let newItem = NSMenuItem(
            title: NativeL10n.menuNewSession,
            action: #selector(menuNewSession),
            keyEquivalent: "n"
        )
        newItem.keyEquivalentModifierMask = [.command]
        newItem.target = self
        newItem.isEnabled = model.canUseBridge
        menu.addItem(newItem)

        let recentItem = NSMenuItem(title: NativeL10n.menuRecentSessions, action: nil, keyEquivalent: "")
        let recentMenu = NSMenu()
        if model.recentSessions.isEmpty {
            let empty = NSMenuItem(title: NativeL10n.menuNoRecentSessions, action: nil, keyEquivalent: "")
            empty.isEnabled = false
            recentMenu.addItem(empty)
        } else {
            for session in model.recentSessions {
                let item = NSMenuItem(
                    title: session.title,
                    action: #selector(menuOpenRecent(_:)),
                    keyEquivalent: ""
                )
                item.target = self
                item.representedObject = session.id
                item.toolTip = session.subtitle
                recentMenu.addItem(item)
            }
        }
        recentItem.submenu = recentMenu
        recentItem.isEnabled = !model.recentSessions.isEmpty
        menu.addItem(recentItem)

        menu.addItem(.separator())

        let reconnectItem = NSMenuItem(
            title: NativeL10n.reconnect,
            action: #selector(menuReconnect),
            keyEquivalent: ""
        )
        reconnectItem.target = self
        menu.addItem(reconnectItem)

        menu.addItem(.separator())

        let aboutItem = NSMenuItem(
            title: NativeL10n.menuAbout,
            action: #selector(menuAbout),
            keyEquivalent: ""
        )
        aboutItem.target = self
        menu.addItem(aboutItem)

        let hideItem = NSMenuItem(
            title: managed ? NativeL10n.menuHideIcon : NativeL10n.menuQuit,
            action: #selector(menuHide),
            keyEquivalent: "q"
        )
        hideItem.keyEquivalentModifierMask = [.command]
        hideItem.target = self
        menu.addItem(hideItem)

        return menu
    }

    @objc private func menuOpenDesktop() {
        openDesktop()
    }

    @objc private func menuNewSession() {
        newSession()
    }

    @objc private func menuOpenRecent(_ sender: NSMenuItem) {
        guard let id = sender.representedObject as? String else { return }
        openRecent(id)
    }

    @objc private func menuReconnect() {
        reconnect()
    }

    @objc private func menuAbout() {
        showAbout()
    }

    @objc private func menuHide() {
        hideIcon()
    }
}

/// A panel that can appear above every Space while another app stays active.
private final class NativeFloatingPanel: NSPanel {
    override var canBecomeKey: Bool { false }
    override var canBecomeMain: Bool { false }
}

/// SwiftUI's hosting view normally eats the first click when its window is not
/// key. The approval panel is deliberately non-key, so opt into first-mouse
/// so the user's first click on Allow / Reject is honored.
private final class FirstMouseHostingView<Content: View>: NSHostingView<Content> {
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
}
