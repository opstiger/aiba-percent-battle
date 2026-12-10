import XCTest

final class AiBASimTapTests: XCTestCase {
    override func setUpWithError() throws {
        continueAfterFailure = false
    }

    func testExecuteTapSequence() throws {
        func numericArgs(_ parts: [String]) -> [Double] {
            // 兼容 tap:0.5:0.3 / tap:0.5@0.3 / tap:0.5_0.3 三种写法
            return parts.dropFirst()
                .flatMap { $0.split(whereSeparator: { $0 == "@" || $0 == "_" }) }
                .compactMap { Double($0) }
        }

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
                // tap:nx:ny —— 归一化坐标（逗号是步骤分隔符，故用冒号/@/_）
                let nums = numericArgs(parts)
                guard nums.count >= 2 else {
                    XCTFail("Invalid tap step: \(step)")
                    return
                }
                let coord = app.coordinate(withNormalizedOffset: CGVector(dx: nums[0], dy: nums[1]))
                coord.tap()
            case "press":
                let nums = numericArgs(parts)
                guard nums.count >= 3 else {
                    XCTFail("Invalid press step: \(step)")
                    return
                }
                let coord = app.coordinate(withNormalizedOffset: CGVector(dx: nums[0], dy: nums[1]))
                coord.press(forDuration: max(0.05, nums[2]))
            case "drag":
                // drag:nx1@ny1@nx2@ny2@dur  —— 用于验证自定义视角拖拽旋转（归一化坐标，@ 分隔避免与步骤逗号冲突）
                let nums = numericArgs(parts)
                guard nums.count >= 5 else {
                    XCTFail("Invalid drag step: \(step)")
                    return
                }
                let start = app.coordinate(withNormalizedOffset: CGVector(dx: nums[0], dy: nums[1]))
                let end = app.coordinate(withNormalizedOffset: CGVector(dx: nums[2], dy: nums[3]))
                start.press(forDuration: 0.12, thenDragTo: end,
                            withVelocity: .default, thenHoldForDuration: 0.12)
                Thread.sleep(forTimeInterval: max(0.05, nums[4]))
            case "pinch":
                // pinch:scale —— >1 张开（拉近），<1 捏合（拉远），用于验证双指缩放
                guard let scale = numericArgs(parts).first else {
                    XCTFail("Invalid pinch step: \(step)")
                    return
                }
                app.pinch(withScale: scale, velocity: scale >= 1 ? 1.0 : -1.0)
                Thread.sleep(forTimeInterval: 0.3)
            default:
                XCTFail("Unknown tap step: \(step)")
                return
            }
        }
    }
}
