// Draw the 24-unit Layers glyph at every native icon resolution.
import CoreGraphics
import Foundation
import ImageIO

enum IconFailure: Error { case usage, context, gradient, encoding }

func render(pixels: Int) throws -> CGImage {
    guard let space = CGColorSpace(name: CGColorSpace.sRGB),
          let ctx = CGContext(data: nil, width: pixels, height: pixels, bitsPerComponent: 8,
                              bytesPerRow: 0, space: space, bitmapInfo: CGImageAlphaInfo.premultipliedLast.rawValue)
        else { throw IconFailure.context }

    let scale = CGFloat(pixels) / 1024
    ctx.translateBy(x: 0, y: CGFloat(pixels))
    ctx.scaleBy(x: scale, y: -scale)
    let plate = CGPath(roundedRect: CGRect(x: 90, y: 90, width: 844, height: 844),
                       cornerWidth: 195, cornerHeight: 195, transform: nil)
    ctx.addPath(plate)
    ctx.clip()

    let graphite = [0.24, 0.13, 0.065].map { gray in
        CGColor(red: gray, green: gray, blue: gray, alpha: 1)
    }
    guard let gradient = CGGradient(colorsSpace: space, colors: graphite as CFArray, locations: [0, 0.55, 1])
        else { throw IconFailure.gradient }
    ctx.drawLinearGradient(gradient, start: CGPoint(x: 210, y: 90), end: CGPoint(x: 820, y: 934),
                           options: [.drawsBeforeStartLocation, .drawsAfterEndLocation])
    ctx.addPath(plate)
    ctx.setLineWidth(8)
    ctx.setStrokeColor(CGColor(gray: 1, alpha: 0.16))
    ctx.strokePath()

    let unit: CGFloat = pixels <= 32 ? 25.5 : 23.5
    ctx.translateBy(x: 512 - unit * 12, y: 512 - unit * 12)
    ctx.scaleBy(x: unit, y: unit)
    ctx.setLineCap(.round)
    ctx.setLineJoin(.round)
    ctx.setLineWidth(pixels <= 32 ? 2.25 : 1.8)
    ctx.setStrokeColor(CGColor(gray: 0.985, alpha: 1))
    ctx.move(to: CGPoint(x: 12, y: 2))
    ctx.addLine(to: CGPoint(x: 22, y: 7))
    ctx.addLine(to: CGPoint(x: 12, y: 12))
    ctx.addLine(to: CGPoint(x: 2, y: 7))
    ctx.closePath()
    for y in [12, 17] {
        ctx.move(to: CGPoint(x: 2, y: y))
        ctx.addLine(to: CGPoint(x: 12, y: y + 5))
        ctx.addLine(to: CGPoint(x: 22, y: y))
    }
    ctx.strokePath()
    guard let result = ctx.makeImage() else { throw IconFailure.context }
    return result
}

guard CommandLine.arguments.count == 2 else { throw IconFailure.usage }
let folder = URL(fileURLWithPath: CommandLine.arguments[1], isDirectory: true)
try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
for points in [16, 32, 128, 256, 512] {
    for factor in [1, 2] {
        let tag = factor == 1 ? "" : "@2x"
        let path = folder.appendingPathComponent("icon_\(points)x\(points)\(tag).png")
        guard let destination = CGImageDestinationCreateWithURL(path as CFURL, "public.png" as CFString, 1, nil)
            else { throw IconFailure.encoding }
        CGImageDestinationAddImage(destination, try render(pixels: points * factor), nil)
        guard CGImageDestinationFinalize(destination) else { throw IconFailure.encoding }
    }
}
