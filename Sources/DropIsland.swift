import SwiftUI
import AppKit
import ImageIO

private let russian = Bundle.main.preferredLocalizations.first == "ru"
private func tr(_ english: String, _ russianText: String) -> String {
    russian ? russianText : english
}

struct Clip: Identifiable {
    let id = UUID()
    let text: String?
    let picture: NSImage?
    let file: URL?
}
struct SavedClip: Codable {
    let text: String?
    let file: URL?
    let image: Data?
    static var location: URL {
        URL.applicationSupportDirectory.appendingPathComponent("DropIsland/Pins.plist")
    }
    static func load(from url:URL = location) throws -> [Clip] {
        guard FileManager.default.fileExists(atPath:url.path) else { return [] }
        return try PropertyListDecoder().decode([SavedClip].self,from:Data(contentsOf:url)).map {
            let picture = $0.image.flatMap { NSImage(data:$0) }
            guard picture != nil || $0.text != nil || $0.file != nil else { throw CocoaError(.fileReadCorruptFile) }
            return Clip(text:$0.text,picture:picture,file:$0.file)
        }
    }
    static func write(_ items:[Clip], to url:URL = location) throws {
        let fm = FileManager.default
        if items.isEmpty {
            if fm.fileExists(atPath:url.path) { try fm.removeItem(at:url) }
            return
        }
        let records = try items.map { item -> SavedClip in
            let data = item.picture?.tiffRepresentation
            guard item.picture == nil || data != nil else { throw CocoaError(.fileWriteUnknown) }
            return SavedClip(text:item.text,file:item.file,image:data)
        }
        try fm.createDirectory(at:url.deletingLastPathComponent(),withIntermediateDirectories:true,attributes:[.posixPermissions:0o700])
        try PropertyListEncoder().encode(records).write(to:url,options:.atomic)
    }
}
class IslandPanel: NSPanel {
    override var canBecomeKey: Bool { true }
}
class Island: NSObject, NSApplicationDelegate, ObservableObject {
    @Published var expanded = false
    @Published var shots = false
    @Published var pins = [Clip]()
    @Published var pinError: String?
    var loadFailed = false
    func isPinned(_ c:Clip) -> Bool { pins.contains { $0.id == c.id } }
    func togglePin(_ c:Clip, deleting:Bool = false) {
        guard !loadFailed else { return }
        let pinned = isPinned(c)
        var updated = pins.filter { $0.id != c.id }
        if !pinned && !deleting { updated.insert(c,at:0) }
        if pinned || !deleting {
            do { try SavedClip.write(updated) }
            catch { pinError = tr("Couldn’t save changes. Please try again.", "Не удалось сохранить изменения. Попробуйте ещё раз."); return }
        }
        pinError = nil
        pins = updated
        clips.removeAll { $0.id == c.id }
        if pinned && !deleting { clips.insert(c,at:0); trimHistory() }
    }
    @Published var clips = [Clip]()
    @Published var files = [URL]()
    @Published var copied: UUID?
    @Published var paused = false
    @Published var failed = false
    @Published var size = min(2,max(0,UserDefaults.standard.object(forKey:"size") as? Int ?? 1)) {
        didSet { UserDefaults.standard.set(size,forKey:"size"); layout() }
    }
    @Published var dx = UserDefaults.standard.double(forKey:"horizontal") {
        didSet { UserDefaults.standard.set(dx,forKey:"horizontal"); layout() }
    }
    @Published var dy = UserDefaults.standard.double(forKey:"vertical") {
        didSet { UserDefaults.standard.set(dy,forKey:"vertical"); layout() }
    }
    var preferences: NSPanel?
    var origin: (NSPoint,CGFloat,CGFloat)?
    var height:CGFloat { [26,30,36][size] }
    var width:CGFloat { [104,132,164][size] }
    var horizontalLimit:CGFloat { max(1,((NSScreen.screens.first?.frame.width ?? 1000)-width)/2-5) }
    var verticalLimit:CGFloat { max(1,(NSScreen.screens.first?.frame.height ?? 800)-height-5) }
    func settings() {
        show(false)
        if preferences == nil {
            let win = NSPanel(contentRect:NSRect(x:0,y:0,width:400,height:302),styleMask:[.titled,.closable,.utilityWindow],backing:.buffered,defer:false)
            win.title = tr("DropIsland Settings", "Настройки DropIsland")
            win.isReleasedWhenClosed = false
            win.hidesOnDeactivate = false
            win.isFloatingPanel = true
            win.contentView = NSHostingView(rootView: Preferences(model:self))
            win.center()
            preferences = win
        }
        NSApp.activate(ignoringOtherApps:true)
        preferences?.makeKeyAndOrderFront(nil)
    }
    func move() {
        let point = NSEvent.mouseLocation
        if origin == nil, let screen = NSScreen.screens.first {
            origin = (point,panel.frame.midX-screen.frame.midX,screen.frame.maxY-panel.frame.maxY)
        }
        guard let (start,x,y) = origin else { return }
        dx = min(horizontalLimit,max(-horizontalLimit,x+point.x-start.x)).rounded()
        dy = min(verticalLimit,max(0,y+start.y-point.y)).rounded()
    }
    var folder = URL(fileURLWithPath: ((UserDefaults(suiteName:"com.apple.screencapture")?.string(forKey:"location") ?? "~/Desktop") as NSString).expandingTildeInPath)
    var panel: IslandPanel!
    var count = NSPasteboard.general.changeCount
    var monitor: Any?
    var tick = 0
    func applicationDidFinishLaunching(_ notification: Notification) {
        do { pins = try SavedClip.load() }
        catch { loadFailed = true; pinError = tr("Couldn’t read pinned items", "Не удалось прочитать закреплённые записи") }
        panel = IslandPanel(contentRect:.zero, styleMask:[.borderless,.nonactivatingPanel], backing:.buffered, defer:false)
        panel.isOpaque = false
        panel.backgroundColor = .clear
        panel.hasShadow = false
        panel.hidesOnDeactivate = false
        panel.level = .statusBar
        panel.collectionBehavior = [.canJoinAllSpaces,.fullScreenAuxiliary,.stationary,.ignoresCycle]
        let host = NSHostingView(rootView: Content(model:self))
        host.sizingOptions = []
        panel.contentView = host
        layout()
        panel.orderFrontRegardless()
        Timer.scheduledTimer(withTimeInterval:0.04,repeats:true) { [weak self] _ in self?.hover() }
        monitor = NSEvent.addGlobalMonitorForEvents(matching:[.leftMouseDown,.rightMouseDown]) { [weak self] _ in
            if NSApp.modalWindow == nil { self?.show(false) }
        }
        NSEvent.addLocalMonitorForEvents(matching:.keyDown) { [weak self] event in
            if event.keyCode == 53 && NSApp.modalWindow == nil { self?.show(false); return nil }
            return event
        }
        Timer.scheduledTimer(withTimeInterval:0.6,repeats:true) { [weak self] _ in
            guard let self else { return }
            self.capture()
            self.tick += 1
            if self.expanded && self.shots && self.tick % 4 == 0 { self.refresh() }
        }
    }
    func applicationDidChangeScreenParameters(_ notification: Notification) { if panel != nil { layout() } }
    func applicationShouldHandleReopen(_ sender:NSApplication, hasVisibleWindows:Bool) -> Bool { show(true); return true }
    @Published var openRect = CGRect.zero
    @Published var smallRect = CGRect.zero
    @Published var canvas = CGRect.zero
    var revision = 0
    var hoverStart: TimeInterval?
    var blocked = false
    var motionEnd: TimeInterval = 0
    func hover() {
        let now = ProcessInfo.processInfo.systemUptime
        let point = NSEvent.mouseLocation
        let small = smallRect.contains(point)
        if !small { blocked = false }
        guard now >= motionEnd, NSEvent.pressedMouseButtons == 0, origin == nil,
              NSApp.modalWindow == nil, preferences?.isVisible != true,
              !blocked else { hoverStart = nil; return }
        let outside = !openRect.insetBy(dx:-5,dy:-5).contains(point) && !small
        guard expanded ? outside : small else { hoverStart = nil; return }
        if hoverStart == nil { hoverStart = now }
        if now - (hoverStart ?? now) >= (expanded ? 0.26 : 0.18) {
            if !expanded {
                if point.x > smallRect.maxX-height-10 { shots = true }
                else if point.x < smallRect.minX+height+10 { shots = false }
            }
            show(!expanded, automatic:true)
        }
    }
    func layout() {
        revision += 1
        smallRect = rect(false)
        openRect = rect(true)
        setCanvas(expanded ? openRect : smallRect)
    }
    func setCanvas(_ frame:CGRect) {
        canvas = frame
        panel.setFrame(frame,display:true)
        panel.contentView?.layoutSubtreeIfNeeded()
    }
    func rect(_ expanded:Bool) -> CGRect {
        guard let screen = NSScreen.screens.first else { return .zero }
        let f = screen.frame
        let bar = screen.safeAreaInsets.top
        let notch = max(0,(screen.auxiliaryTopRightArea?.minX ?? 0)-(screen.auxiliaryTopLeftArea?.maxX ?? 0))
        let centered = abs(dx)<1 && dy<1 && notch>0
        let w = expanded ? max([392.0,436,490][size],notch+220) : (centered ? notch+2*(height+12) : width)
        let x = min(f.maxX-w-4,max(f.minX+4,f.midX+dx-w/2))
        let overlaps = notch>0 && abs(x+w/2-f.midX)<(w+notch)/2
        let menuHeight = floor(f.maxY - screen.visibleFrame.maxY)
        let docked = dy <= 5 && menuHeight >= 18 && (centered || !overlaps)
        let inset = max(2, floor((menuHeight-height)/2))
        let compact = docked ? menuHeight-2*inset : height
        let h: CGFloat = expanded ? max(height,34,bar)+374 : compact
        let margin: CGFloat = docked ? inset : (overlaps ? bar+4 : 2)
        let top: CGFloat = docked ? margin : max(margin,dy)
        let y = max(f.minY+4,f.maxY-top-h)
        return NSRect(x:x.rounded(),y:y.rounded(),width:w,height:h)
    }
    func show(_ value:Bool, automatic:Bool = false) {
        guard value != expanded else { return }
        hoverStart = nil
        blocked = !value && smallRect.contains(NSEvent.mouseLocation)
        revision += 1
        let token = revision
        let reduced = NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
        let duration = reduced ? 0.0 : (value ? 0.42 : 0.32)
        motionEnd = ProcessInfo.processInfo.systemUptime + duration
        setCanvas(openRect.union(smallRect))
        if value {
            if !automatic { panel.makeKeyAndOrderFront(nil) }
            if shots { refresh() }
        }
        let animation: Animation = value ? .spring(response:0.31,dampingFraction:0.86) : .easeInOut(duration:0.28)
        withAnimation(reduced ? nil : animation) { expanded = value }
        DispatchQueue.main.asyncAfter(deadline:.now()+duration) { [weak self] in
            guard let self, self.revision == token else { return }
            self.setCanvas(value ? self.openRect : self.smallRect)
        }
    }
    func clearClipboard() {
        count = NSPasteboard.general.clearContents()
        copied = nil
        clips.removeAll()
    }
    func capture() {
        let p = NSPasteboard.general
        guard count != p.changeCount else { return }
        count = p.changeCount
        guard !paused, let types = p.types, !types.contains(where:{ type in
            ["concealed","transient","autogenerated","org.nspasteboard.sensitive","1password"].contains(where:type.rawValue.lowercased().contains)
        }) else { return }
        let file = (p.readObjects(forClasses:[NSURL.self],options:[.urlReadingFileURLsOnly:true]) as? [URL])?.first
        let string = file == nil ? p.string(forType:.string) : nil
        let picture = file == nil && string == nil ? NSImage(pasteboard:p) : nil
        guard file != nil || picture != nil || string?.isEmpty == false else { return }
        if file != nil || string != nil {
            if pins.contains(where:{ $0.file == file && $0.text == string }) { return }
            clips.removeAll { $0.file == file && $0.text == string } }
        clips.insert(Clip(text:string,picture:picture,file:file),at:0)
        trimHistory()
    }
    func trimHistory() {
        var images = 0
        clips = Array(clips.prefix(40).filter { if $0.picture != nil { images += 1; return images <= 6 }; return true })
    }
    func copy(_ item:Clip) {
        let p = NSPasteboard.general
        p.clearContents()
        let ok:Bool
        if let file = item.file { ok = p.writeObjects([file as NSURL]) }
        else if let picture = item.picture { ok = p.writeObjects([picture]) }
        else { ok = p.setString(item.text ?? "",forType:.string) }
        count = p.changeCount
        if ok {
            copied = item.id
            DispatchQueue.main.asyncAfter(deadline:.now()+1.3) { if self.copied == item.id { self.copied = nil } }
        }
    }
    func choose() {
        let picker = NSOpenPanel()
        picker.canChooseFiles = false
        picker.canChooseDirectories = true
        picker.level = .popUpMenu
        if picker.runModal() == .OK, let url = picker.url { folder = url; refresh() }
    }
    func refresh() {
        let dir = folder
        DispatchQueue.global(qos:.utility).async {
            let entries = try? FileManager.default.contentsOfDirectory(at:dir,includingPropertiesForKeys:[.contentModificationDateKey],options:.skipsHiddenFiles)
            let result = (entries ?? []).filter { url in
                guard ["png","jpg","jpeg","heic","tiff","webp"].contains(url.pathExtension.lowercased()) else { return false }
                let name = url.lastPathComponent.lowercased().precomposedStringWithCanonicalMapping
                return ["screenshot","screen shot","снимок экрана","скриншот"].contains(where:name.contains) || getxattr(url.path,"com.apple.metadata:kMDItemIsScreenCapture",nil,0,0,0) >= 0
            }.sorted { a,b in
                func date(_ u:URL)->Date { (try? u.resourceValues(forKeys:[.contentModificationDateKey]).contentModificationDate) ?? .distantPast }
                return date(a) > date(b)
            }
            DispatchQueue.main.async {
                guard self.folder == dir else { return }
                self.failed = entries == nil
                let list = Array(result.prefix(60))
                if list != self.files { self.files = list }
            }
        }
    }
}
struct Shot: View {
    let url: URL
    static let cache = NSCache<NSURL,NSImage>()
    var thumb:NSImage? {
        if let img = Self.cache.object(forKey:url as NSURL) { return img }
                guard let src = CGImageSourceCreateWithURL(url as CFURL,nil),
                      let cg = CGImageSourceCreateThumbnailAtIndex(src,0,[kCGImageSourceCreateThumbnailFromImageAlways:true,kCGImageSourceThumbnailMaxPixelSize:420,kCGImageSourceCreateThumbnailWithTransform:true] as CFDictionary) else { return nil }
                let img = NSImage(cgImage:cg,size:.zero)
            
        Self.cache.setObject(img,forKey:url as NSURL)
        return img
    }
    var body: some View {
        Color.white.opacity(0.09).frame(height:105)
            .overlay {
                if let thumb { Image(nsImage:thumb).resizable().scaledToFit() }
                else { Image(systemName:"photo") }
            }
            .clipShape(RoundedRectangle(cornerRadius:13))
            .onDrag { NSItemProvider(object:url as NSURL) }
            .contextMenu {
                Button(tr("Show in Finder", "Показать в Finder")) { NSWorkspace.shared.activateFileViewerSelecting([url]) }
                Button(tr("Open", "Открыть")) { NSWorkspace.shared.open(url) }
            }
            .help(url.lastPathComponent)

    }
}
struct Preferences: View {
    @ObservedObject var model:Island
    var body: some View {
        VStack(alignment:.leading,spacing:17) {
            Label(tr("Island size", "Размер островка"),systemImage:"rectangle.expand.vertical").font(.headline)
            Picker(tr("Size", "Размер"),selection:$model.size) {
                Text(tr("Small", "Маленький")).tag(0)
                Text(tr("Medium", "Средний")).tag(1)
                Text(tr("Large", "Большой")).tag(2)
            }.labelsHidden().pickerStyle(.segmented)
            VStack(spacing:10) {
                HStack { Text(tr("Horizontal", "По горизонтали")).frame(width:110,alignment:.leading)
                    Slider(value:$model.dx,in:(-model.horizontalLimit)...model.horizontalLimit,step:1)
                }
                HStack { Text(tr("Top offset", "Отступ сверху")).frame(width:110,alignment:.leading)
                    Slider(value:$model.dy,in:0...model.verticalLimit,step:1)
                }
            }
            Text(tr("Drag the bar between the icons to move the island. Changes are saved automatically.", "Можно перетащить островок за полоску между значками. Изменения сохраняются автоматически."))
                .font(.callout).foregroundStyle(.secondary).fixedSize(horizontal:false,vertical:true)
            Divider()
            HStack {
                Button(tr("Top center", "По центру сверху")) { model.dx = 0; model.dy = 0 }
                Spacer()
                Button(tr("Done", "Готово")) { model.preferences?.orderOut(nil) }.keyboardShortcut(.defaultAction)
            }
        }.padding(22).frame(width:400).preferredColorScheme(.dark)
    }
}
struct Content: View {
    @ObservedObject var model:Island
    let mint = Color(red:0.36,green:0.94,blue:0.76)
    let blue = Color(red:0.40,green:0.72,blue:1)
    func shortcut(_ shots:Bool)->some View {
        Button {
            model.shots = shots
            model.show(true)
        } label: {
            Image(systemName:shots ? "photo.fill" : (model.paused ? "pause.fill":"doc.on.doc.fill"))
                .font(.system(size:min(model.height,model.smallRect.height) * (shots ? 0.48 : 0.51),weight:.medium))
                .foregroundStyle(shots ? blue:mint).frame(width:model.height+10,height:model.smallRect.height).contentShape(Rectangle())
        }.help(shots ? tr("Screenshots", "Снимки экрана"):tr("Clipboard history", "История буфера"))
    }
    func empty(_ symbol:String,_ title:String,_ detail:String)->some View {
        VStack(spacing:9) {
            Image(systemName:symbol).font(.system(size:32)).foregroundStyle(model.shots ? blue:mint).padding(.bottom,5)
            Text(title).font(.headline)
            Text(detail).foregroundStyle(.secondary).multilineTextAlignment(.center)
        }.frame(maxWidth:.infinity,maxHeight:.infinity)
    }
    func row(_ c:Clip)->some View {
        HStack(spacing:12) {
            if let img = c.picture { Image(nsImage:img).resizable().scaledToFit().frame(width:58,height:40) }
            else { Image(systemName:c.file == nil ? "text.alignleft":"doc.fill").foregroundStyle(mint).frame(width:24) }
            Text(c.text ?? c.file?.lastPathComponent ?? tr("Image", "Изображение")).lineLimit(2).frame(maxWidth:.infinity,alignment:.leading)
            Button { model.togglePin(c) } label: {
                Image(systemName:model.isPinned(c) ? "pin.fill" : "pin")
                    .font(.system(size:14,weight:.medium))
                    .foregroundStyle(model.isPinned(c) ? mint : Color.white.opacity(0.65))
                    .frame(width:30,height:34).contentShape(Rectangle())
            }.help(model.isPinned(c) ? tr("Unpin", "Открепить") : tr("Pin and save on this Mac", "Закрепить и сохранить на этом Mac"))
             .accessibilityLabel(model.isPinned(c) ? tr("Unpin", "Открепить") : tr("Pin", "Закрепить"))
            Button { model.copy(c) } label: {
                Image(systemName:model.copied == c.id ? "checkmark":"doc.on.doc")
                    .font(.system(size:15,weight:.medium)).foregroundStyle(model.copied == c.id ? mint:blue)
                    .frame(width:34,height:34).background(.white.opacity(0.08),in:Circle())
            }.help(tr("Copy", "Скопировать")).accessibilityLabel(tr("Copy", "Скопировать"))
        }.padding(10).background(.white.opacity(0.075),in:RoundedRectangle(cornerRadius:16))
        .contextMenu { Button(tr("Remove from history", "Удалить из истории")) { model.togglePin(c,deleting:true) } }
    }
    var body: some View {
        let rect = model.expanded ? model.openRect : model.smallRect
        VStack(spacing:0) {
            HStack(spacing:0) {
                if model.expanded {
                    Button { model.show(false) } label: { Image(systemName:"chevron.up").frame(width:56,height:30) }.help(tr("Collapse", "Свернуть"))
                    Spacer()
                    Button { model.settings() } label: {
                        Image(systemName:"gearshape").frame(width:32,height:30).contentShape(Rectangle())
                    }.help(tr("Settings", "Настройки")).accessibilityLabel(tr("Settings", "Настройки"))
                    Menu {
                        Button(model.paused ? tr("Resume recording", "Возобновить запись"):tr("Pause recording", "Приостановить запись")) { model.paused.toggle() }
                        Button(tr("Clear history except pins", "Очистить историю, кроме закреплённых")) { model.clips.removeAll() }
                        Button(tr("Screenshot folder…", "Папка снимков…")) { model.choose() }
                        Divider()
                        Button(tr("Quit DropIsland", "Завершить DropIsland")) { NSApp.terminate(nil) }
                    } label: { Image(systemName:"ellipsis.circle") }.menuStyle(.borderlessButton).menuIndicator(.hidden).frame(width:44)
                } else {
                    shortcut(false)
                    Color.clear
                        .overlay { Capsule().fill(.white.opacity(0.32)).frame(width:18,height:3) }
                        .contentShape(Rectangle())
                        .gesture(DragGesture(minimumDistance:2,coordinateSpace:.global)
                            .onChanged { _ in model.move() }
                            .onEnded { _ in model.origin = nil })
                        .onTapGesture { model.show(true) }
                        .help(tr("Drag to move", "Перетащите для перемещения"))
                    shortcut(true)
                }
            }.font(.system(size:15,weight:.medium)).frame(maxHeight:.infinity)
            if model.expanded {
                VStack(spacing:12) {
                    Picker("",selection:$model.shots) {
                        Text(tr("Clipboard", "Буфер обмена")).tag(false)
                        Text(tr("Screenshots", "Снимки экрана")).tag(true)
                    }.labelsHidden().pickerStyle(.segmented).controlSize(.large)
                    .onChange(of:model.shots) { if model.shots { model.refresh() } }
                    if model.shots {
                        if model.files.isEmpty {
                            empty("camera.viewfinder",model.failed ? tr("Can’t access folder", "Нет доступа к папке"):tr("No screenshots yet", "Снимков пока нет"),tr("Take a screenshot with ⇧⌘3 or ⇧⌘4", "Сделайте снимок с помощью ⇧⌘3 или ⇧⌘4"))
                        } else {
                            ScrollView {
                                LazyVGrid(columns:[GridItem(.flexible()),GridItem(.flexible())],spacing:9) {
                                    ForEach(model.files,id:\.self) { Shot(url:$0) }
                                }
                            }
                        }
                        HStack {
                            Text(tr("Drag a screenshot into another window", "Перетащите снимок в нужное окно"))
                            Spacer()
                            Button(tr("Choose folder…", "Выбрать папку…")) { model.choose() }.foregroundStyle(blue)
                        }.font(.caption).foregroundStyle(.secondary)
                    } else {
                        if let error = model.pinError { Text(error).font(.caption).foregroundStyle(.orange) }
                        if model.clips.isEmpty && model.pins.isEmpty {
                            empty("doc.on.clipboard",tr("Your history is empty", "История пуста"),tr("Copy text or an image with ⌘C", "Скопируйте текст или изображение с помощью ⌘C"))
                        } else {
                            ScrollView { LazyVStack(spacing:7) { ForEach(model.pins + model.clips) { row($0) } } }
                        }
                        HStack {
                            Button { model.paused.toggle() } label: {
                                Label(model.paused ? tr("Resume", "Продолжить"):tr("Pause", "Пауза"),systemImage:model.paused ? "play.fill":"pause.fill")
                            }.foregroundStyle(mint)
                            Spacer()
                            Text(tr("\(model.clips.count) of 40", "\(model.clips.count) из 40")).foregroundStyle(.secondary)
                            Spacer()
                            Button(role:.destructive) { model.clearClipboard() } label: {
                                Label(tr("Clear clipboard", "Очистить буфер"),systemImage:"trash")
                                    .padding(.horizontal,9).padding(.vertical,6)
                                    .background(Color.red.opacity(0.13),in:Capsule())
                            }.foregroundStyle(Color(red:1,green:0.42,blue:0.4))
                             .help(tr("Clear the macOS clipboard and history except pinned items", "Очистить буфер macOS и историю, кроме закреплённых записей"))
                        }.font(.caption)
                    }
                }.padding(.horizontal,17).padding(.bottom,18).frame(width:model.openRect.width,height:374)
                .transition(.opacity.combined(with:.offset(y:-14)))
            }
        }
        .frame(width:rect.width,height:rect.height,alignment:.top)
        .buttonStyle(.plain)
        .foregroundStyle(.white)
        .background(LinearGradient(colors:[.black,Color(white:model.expanded ? 0.075:0)],startPoint:.top,endPoint:.bottom))
        .clipShape(RoundedRectangle(cornerRadius:model.expanded ? 26:model.smallRect.height/2,style:.continuous))
        .overlay { RoundedRectangle(cornerRadius:model.expanded ? 26:model.smallRect.height/2,style:.continuous).strokeBorder(.white.opacity(0.11),lineWidth:0.6).allowsHitTesting(false) }
        .offset(x:rect.minX-model.canvas.minX,y:model.canvas.maxY-rect.maxY)
        .frame(width:model.canvas.width,height:model.canvas.height,alignment:.topLeading)
        .preferredColorScheme(.dark)
    }
}
let app = NSApplication.shared
let island = Island()
app.setActivationPolicy(.accessory)
app.delegate = island
app.run()
