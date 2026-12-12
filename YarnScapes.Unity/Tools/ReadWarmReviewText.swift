import Foundation
import Vision
import ImageIO

// Read only what is present in the screenshot crop; the original Unity labels are not inputs.
guard CommandLine.arguments.count > 1 else { exit(2) }
var output: [String: [String]] = [:]
for file in CommandLine.arguments.dropFirst() {
    let request = VNRecognizeTextRequest()
    request.recognitionLevel = .accurate
    request.recognitionLanguages = ["en-US"]
    request.usesLanguageCorrection = false
    let url = URL(fileURLWithPath: file)
    try VNImageRequestHandler(url: url).perform([request])
    output[url.lastPathComponent] = (request.results ?? []).compactMap { $0.topCandidates(1).first?.string }
}
let data = try JSONSerialization.data(withJSONObject: output, options: [.sortedKeys])
FileHandle.standardOutput.write(data)
