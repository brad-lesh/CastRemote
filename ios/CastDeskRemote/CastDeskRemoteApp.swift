import SwiftUI
import UIKit

@main
final class CastDeskRemoteAppDelegate: UIResponder, UIApplicationDelegate {
    var window: UIWindow?

    func application(
        _ application: UIApplication,
        didFinishLaunchingWithOptions launchOptions: [UIApplication.LaunchOptionsKey: Any]? = nil
    ) -> Bool {
        let window = UIWindow(frame: UIScreen.main.bounds)
        window.backgroundColor = UIColor(red: 0.08, green: 0.09, blue: 0.08, alpha: 1)
        window.rootViewController = UIHostingController(rootView: RemoteView(session: RemoteSession()))
        window.makeKeyAndVisible()
        self.window = window
        return true
    }
}
