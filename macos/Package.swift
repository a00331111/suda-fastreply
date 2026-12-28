// swift-tools-version:5.9
import PackageDescription

let package = Package(
    name: "FastReply",
    platforms: [.macOS(.v13)],
    products: [
        .executable(name: "FastReply", targets: ["FastReply"])
    ],
    targets: [
        .executableTarget(
            name: "FastReply",
            path: "Sources/FastReply",
            linkerSettings: [
                .linkedFramework("AppKit"),
                .linkedFramework("Carbon")
            ]
        )
    ]
)