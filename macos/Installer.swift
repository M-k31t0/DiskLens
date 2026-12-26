import AppKit

// The two interactive icons and their labels are supplied by Finder. Keep the
// middle of the artwork quiet and draw the directional cue between them.
let directory = URL(fileURLWithPath:CommandLine.arguments[1], isDirectory:true)
let width:CGFloat = 660, height:CGFloat = 454
let axis:CGFloat = 212

func color(_ rgb:Int, _ alpha:CGFloat = 1) -> NSColor {
    NSColor(srgbRed:CGFloat(rgb >> 16)/255,green:CGFloat((rgb >> 8)&255)/255,
            blue:CGFloat(rgb & 255)/255,alpha:alpha)
}

func point(_ x:CGFloat, _ y:CGFloat) -> NSPoint {NSPoint(x:x,y:height-y)}

func wash(_ x:CGFloat,_ y:CGFloat,_ radius:CGFloat,_ rgb:Int,_ opacity:CGFloat) {
    let s = color(rgb,opacity)
    NSGradient(starting:s,ending:s.withAlphaComponent(0))!
        .draw(fromCenter:point(x,y),radius:0,toCenter:point(x,y),radius:radius,options:[])
}

func title(_ text:String,_ y:CGFloat,_ size:CGFloat,_ weight:NSFont.Weight,_ rgb:Int) {
    let font = NSFont.systemFont(ofSize:size,weight:weight)
    let line = NSAttributedString(string:text,attributes:[.font:font,.foregroundColor:color(rgb)])
    let bounds = line.size()
    line.draw(at:point((width-bounds.width)/2,y+bounds.height/2))
}

// A folded ribbon along each edge extends past the window. The composition
// still fits when Finder adds its optional status and path bars at the bottom.
func ribbon(_ a:NSPoint, _ first:NSPoint, _ second:NSPoint, _ b:NSPoint,
            _ return1:NSPoint,_ return2:NSPoint,_ colors:[NSColor],_ angle:CGFloat) {
    let band=NSBezierPath()
    band.move(to:a)
    band.curve(to:b,controlPoint1:first,controlPoint2:second)
    band.curve(to:a,controlPoint1:return1,controlPoint2:return2)
    band.close()
    NSGradient(colors:colors)!.draw(in:band,angle:angle)
    color(0xffffff,0.62).setStroke()
    band.lineWidth=0.8
    band.stroke()
}

func artwork() {
    let canvas=NSRect(x:0,y:0,width:width,height:height)
    NSGradient(colors:[color(0xc8e8ff),color(0xfafcff),color(0xd6dfff)])!.draw(in:canvas,angle:0)
    wash(336,122,326,0xffffff,0.94)
    wash(648,0,260,0x8f85ff,0.70)
    wash(0,337,287,0x00baff,0.55)
    wash(605,459,316,0x5c57ef,0.61)
    ribbon(point(-50,-83),point(64,365),point(494,531),point(775,233),
           point(421,517),point(12,241),[color(0xf2ffff,0.80),color(0x95d3ff,0.32),color(0x7466f5,0.86)],-36)
    ribbon(point(-64,69),point(17,327),point(276,436),point(536,468),
           point(319,508),point(-67,431),[color(0x2fc0ff,0.77),color(0x266eff,0.47),color(0xbee2ff,0.1)],-39)
    ribbon(point(-99,50),point(3,330),point(113,442),point(402,490),
           point(78,497),point(-42,470),[color(0x16dcca,0.92),color(0x4eb5ff,0.76),color(0x4998ff,0.2)],-31)
    ribbon(point(408,-82),point(674,57),point(589,192),point(726,286),
           point(680,230),point(794,-22),[color(0xc0eeff,0.4),color(0x666bff,0.67),color(0x7950f2,0.72)],-50)
    ribbon(point(525,-62),point(749,147),point(714,395),point(76,480),
           point(680,462),point(869,125),[color(0x74baff,0.2),color(0x8a6df8,0.72),color(0xecafff,0.66)],23)
    wash(305,230,227,0xf5fbff,0.67)
    title("DiskLens",58,37,.bold,0x102748)
    title("右のフォルダにドラッグしてインストール",101,16,.medium,0x344c70)
    let arrow=NSBezierPath()
    arrow.move(to:point(291,axis))
    arrow.line(to:point(369,axis))
    arrow.move(to:point(348,axis-21))
    arrow.line(to:point(369,axis))
    arrow.line(to:point(348,axis+21))
    let shape=arrow.cgPath.copy(strokingWithWidth:7,lineCap:.round,lineJoin:.round,miterLimit:2)
    NSGradient(starting:color(0x1e9eff),ending:color(0x5553f6))!.draw(in:NSBezierPath(cgPath:shape),angle:0)
}

func render(_ size:NSSize, scale:Int, file:URL, draw:() -> Void) throws {
    let rep=NSBitmapImageRep(bitmapDataPlanes:nil,pixelsWide:Int(size.width)*scale,pixelsHigh:Int(size.height)*scale,
                            bitsPerSample:8,samplesPerPixel:4,hasAlpha:true,isPlanar:false,
                            colorSpaceName:.deviceRGB,bytesPerRow:0,bitsPerPixel:0)!
    NSGraphicsContext.saveGraphicsState()
    NSGraphicsContext.current=NSGraphicsContext(bitmapImageRep:rep)!
    let transform=NSAffineTransform()
    transform.scale(by:CGFloat(scale))
    transform.concat()
    draw()
    NSGraphicsContext.restoreGraphicsState()
    try rep.representation(using:.png,properties:[:])!.write(to:file)
}

if CommandLine.arguments.count==2 {
    for scale in [1,2] {
        let name=scale==1 ? "Installer.png":"Installer@2x.png"
        try render(NSSize(width:width,height:height),scale:scale,
                   file:directory.appendingPathComponent(name),draw:artwork)
    }
} else {
    // Only the CI preview includes icon images. The actual installer has an
    // empty drop zone for Finder's interactive application and folder link.
    guard let art=NSImage(contentsOf:directory.appendingPathComponent(".background.tiff")),
          art.size==NSSize(width:width,height:height),
          [1,2].allSatisfy({ scale in art.representations.contains {
              $0.pixelsWide==Int(width)*scale && $0.pixelsHigh==Int(height)*scale
          }}) else {fatalError("Missing standard or Retina installer artwork")}
    print("PASS: Standard and Retina installer artwork")
    let size=NSSize(width:width,height:378)
    try render(size,scale:2,file:URL(fileURLWithPath:CommandLine.arguments[2])) {
        art.draw(in:NSRect(origin:.zero,size:size),
                 from:NSRect(x:0,y:height-size.height,width:width,height:size.height),operation:.copy,fraction:1)
        for (file,name,x) in [("DiskLens.app","DiskLens",159),("Applications","Applications",501)] {
            let icon=NSWorkspace.shared.icon(forFile:directory.appendingPathComponent(file).path)
            icon.draw(in:NSRect(x:CGFloat(x)-60,y:size.height-axis-60,width:120,height:120))
            let text=NSAttributedString(string:name,attributes:[.font:NSFont.systemFont(ofSize:14),.foregroundColor:NSColor.black])
            text.draw(at:NSPoint(x:CGFloat(x)-text.size().width/2,y:size.height-axis-79-text.size().height/2))
        }
    }
}
