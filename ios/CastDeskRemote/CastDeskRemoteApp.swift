import SwiftUI
import UIKit

@main
struct CastDeskRemoteApp: App {
    @Environment(\.scenePhase) private var scenePhase
    @State private var session = RemoteSession()

    init() {
        UITextField.appearance().smartDashesType = .no
        UITextField.appearance().smartQuotesType = .no
        UITextField.appearance().smartInsertDeleteType = .no
    }

    var body: some Scene {
        WindowGroup {
            RemoteView(session: session)
                .preferredColorScheme(.dark)
                .onChange(of: scenePhase) { _, phase in
                    if phase == .active {
                        session.resumeIfNeeded()
                    } else if phase == .background {
                        session.noteBackground()
                    }
                }
        }
    }
}
