import XCTest

final class AiBASimTapTests: XCTestCase {
    override func setUpWithError() throws {
        continueAfterFailure = false
    }

    func testExecuteTapSequence() throws {
        let env = ProcessInfo.processInfo.environment
        let bundleId = env["AIBA_BUNDLE_ID"] ?? "com.aiba.basketball.dev"
        let outDir = env["AIBA_TAP_OUT_DIR"] ?? "/tmp/aiba-sim-tap-out"
        let rawSteps = env["AIBA_TAP_STEPS"] ?? "wait:8,shot:01_sim_boot_or_menu"

        try FileManager.default.createDirectory(atPath: outDir, withIntermediateDirectories: true)

        let app = XCUIApplication(bundleIdentifier: bundleId)
        app.launchArguments = ["-aibaSilent", "1"]
        app.launch()

        // Wait until the Unity app process runs in foreground
        _ = app.wait(for: .runningForeground, timeout: 25.0)

        let steps = rawSteps.split(separator: ",").map { $0.trimmingCharacters(in: .whitespacesAndNewlines) }
        for step in steps where !step.isEmpty {
            let parts = step.split(separator: ":").map(String.init)
            switch parts[0] {
            case "wait":
                let sec = parts.count >= 2 ? (Double(parts[1]) ?? 1.0) : 1.0
                Thread.sleep(forTimeInterval: max(0.1, sec))
            case "waitready":
                let maxSec = parts.count >= 2 ? (Double(parts[1]) ?? 20.0) : 20.0
                let deadline = Date().addingTimeInterval(maxSec)
                while Date() < deadline {
                    if XCUIScreen.main.screenshot().pngRepresentation.count > 150_000 {
                        break
                    }
                    Thread.sleep(forTimeInterval: 1.0)
                }
            case "shot":
                let name = parts.count >= 2 ? parts[1] : "shot"
                let png = XCUIScreen.main.screenshot().pngRepresentation
                let url = URL(fileURLWithPath: outDir).appendingPathComponent("\(name).png")
                try png.write(to: url)
            case "tap":
                guard parts.count >= 3,
                      let nx = Double(parts[1]),
                      let ny = Double(parts[2]) else {
                    XCTFail("Invalid tap step: \(step)")
                    return
                }
                let coord = app.coordinate(withNormalizedOffset: CGVector(dx: nx, dy: ny))
                coord.tap()
            case "press":
                guard parts.count >= 4,
                      let nx = Double(parts[1]),
                      let ny = Double(parts[2]),
                      let dur = Double(parts[3]) else {
                    XCTFail("Invalid press step: \(step)")
                    return
                }
                let coord = app.coordinate(withNormalizedOffset: CGVector(dx: nx, dy: ny))
                coord.press(forDuration: max(0.05, dur))
            default:
                XCTFail("Unknown tap step: \(step)")
                return
            }
        }
    }
}
