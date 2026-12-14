// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "CastDeskRemoteCore",
    products: [
        .library(name: "CastDeskRemoteCore", targets: ["CastDeskRemoteCore"]),
    ],
    targets: [
        .target(name: "CastDeskRemoteCore", path: "Sources/CastDeskRemoteCore"),
        .testTarget(
            name: "CastDeskRemoteCoreTests",
            dependencies: ["CastDeskRemoteCore"],
            path: "Tests/CastDeskRemoteCoreTests"
        ),
    ]
)
