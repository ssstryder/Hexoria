import AVFoundation
import AppKit
// encode <folder of jpegs> <out.mp4> <fps> <bitrate>
let a = CommandLine.arguments
let folder = URL(fileURLWithPath: a[1]), out = URL(fileURLWithPath: a[2]), fps = Int32(a[3])!, rate = Int(a[4])!
let files = try! FileManager.default.contentsOfDirectory(at: folder, includingPropertiesForKeys: nil).filter { $0.pathExtension == "jpg" }.sorted { $0.path < $1.path }.enumerated().filter { a.count <= 5 || $0.offset % 2 == 0 }.map { $0.element }
let small = a.count > 5
let size = small ? (1280, 720) : (1920, 1080)
let writer = try! AVAssetWriter(outputURL: out, fileType: .mp4)
writer.shouldOptimizeForNetworkUse = true
let input = AVAssetWriterInput(mediaType: .video, outputSettings: [
  AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: size.0, AVVideoHeightKey: size.1,
  AVVideoColorPropertiesKey: [AVVideoColorPrimariesKey: AVVideoColorPrimaries_ITU_R_709_2, AVVideoTransferFunctionKey: AVVideoTransferFunction_ITU_R_709_2, AVVideoYCbCrMatrixKey: AVVideoYCbCrMatrix_ITU_R_709_2],
  AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: rate, AVVideoProfileLevelKey: AVVideoProfileLevelH264HighAutoLevel, AVVideoMaxKeyFrameIntervalKey: 120]])
input.expectsMediaDataInRealTime = false
let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: input, sourcePixelBufferAttributes: [
  kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA, kCVPixelBufferWidthKey as String: size.0, kCVPixelBufferHeightKey as String: size.1])
writer.add(input); writer.startWriting(); writer.startSession(atSourceTime: .zero)
let space = CGColorSpace(name: CGColorSpace.sRGB)!
for (i, f) in files.enumerated() { autoreleasepool {
  while !input.isReadyForMoreMediaData { usleep(2000) }
  var b: CVPixelBuffer?; CVPixelBufferPoolCreatePixelBuffer(nil, adaptor.pixelBufferPool!, &b)
  let src = CGImageSourceCreateWithURL(f as CFURL, nil)!, img = CGImageSourceCreateImageAtIndex(src, 0, nil)!
  CVPixelBufferLockBaseAddress(b!, [])
  let c = CGContext(data: CVPixelBufferGetBaseAddress(b!), width: size.0, height: size.1, bitsPerComponent: 8, bytesPerRow: CVPixelBufferGetBytesPerRow(b!), space: space, bitmapInfo: CGImageAlphaInfo.premultipliedFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)!
  c.interpolationQuality = .high
  c.draw(img, in: CGRect(x: 0, y: 0, width: size.0, height: size.1))
  CVPixelBufferUnlockBaseAddress(b!, [])
  if !adaptor.append(b!, withPresentationTime: CMTime(value: Int64(i), timescale: fps)) { print(writer.error as Any); exit(1) }
} }
input.markAsFinished()
let done = DispatchSemaphore(value: 0); writer.finishWriting { done.signal() }; done.wait()
print("frames \(files.count), seconds \(Double(files.count) / Double(fps)), status \(writer.status.rawValue)")
