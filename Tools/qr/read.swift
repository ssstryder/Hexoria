// Prints what macOS reads from each picture with a QR code.
import CoreImage
import Foundation
let detector = CIDetector(ofType: CIDetectorTypeQRCode, context: nil, options: [CIDetectorAccuracy: CIDetectorAccuracyHigh])!
for path in CommandLine.arguments.dropFirst() {
    guard let image = CIImage(contentsOf: URL(fileURLWithPath: path)) else { print("\(path): not a picture"); continue }
    let texts = detector.features(in: image).compactMap { ($0 as? CIQRCodeFeature)?.messageString }
    print("\((path as NSString).lastPathComponent): \(texts)")
}
