#!/usr/bin/env python3
"""
render_ascii.py - High-precision ASCII Art, Diagram, and Table Renderer for Visual Inspection.
Renders preformatted monospaced text to PNG images with optional column rulers,
line numbers, and alignment grid overlays.

Usage via UV:
    uv run --with pillow python render_ascii.py --file <path> [--start-line N] [--end-line M] [options]
"""

import argparse
import os
import sys
import datetime
from pathlib import Path
from PIL import Image, ImageDraw, ImageFont


def get_monospace_font(font_name=None, font_size=15):
    """Finds a reliable monospaced font with Unicode box-drawing support."""
    candidate_paths = []
    
    if font_name:
        candidate_paths.append(font_name)
    
    # Windows standard monospaced fonts with rich box-drawing glyphs
    windows_fonts = os.environ.get("WINDIR", "C:\\Windows") + "\\Fonts"
    candidate_paths.extend([
        os.path.join(windows_fonts, "CascadiaMono.ttf"),
        os.path.join(windows_fonts, "CascadiaCode.ttf"),
        os.path.join(windows_fonts, "consola.ttf"),
        os.path.join(windows_fonts, "cour.ttf"),
        os.path.join(windows_fonts, "lucon.ttf"),
    ])

    for path in candidate_paths:
        if os.path.exists(path):
            try:
                return ImageFont.truetype(path, font_size)
            except Exception:
                continue

    # Fallback to PIL default font
    return ImageFont.load_default()


def build_ruler(width_chars):
    """Constructs a 2-line monospaced column ruler."""
    # Line 1: Tens digits (0         1         2         ...)
    # Line 2: Units / tick markers (....:....|....:....|...)
    tens_line = []
    ticks_line = []
    
    for col in range(width_chars):
        if col % 10 == 0:
            tens_digit = str((col // 10) % 10)
            tens_line.append(tens_digit)
            ticks_line.append("|")
        elif col % 5 == 0:
            tens_line.append(" ")
            ticks_line.append(":")
        else:
            tens_line.append(" ")
            ticks_line.append(".")
            
    return "".join(tens_line), "".join(ticks_line)


def render_ascii(
    lines,
    output_path,
    start_line_num=1,
    show_ruler=True,
    show_line_numbers=True,
    show_grid=False,
    highlight_trailing=True,
    theme="dark",
    font_name=None,
    font_size=15,
):
    """Renders a list of ASCII text lines into a PNG image."""
    font = get_monospace_font(font_name, font_size)
    
    # Measure character cell dimensions
    bbox = font.getbbox("M")
    char_w = bbox[2] - bbox[0]
    char_h = bbox[3] - bbox[1]
    line_h = int(font_size * 1.45)
    
    # Theme palettes
    if theme == "light":
        bg_color = (255, 255, 255)
        text_color = (17, 17, 17)
        gutter_bg = (240, 240, 240)
        gutter_fg = (120, 120, 120)
        ruler_fg = (0, 102, 204)
        ruler_bg = (245, 248, 255)
        grid_color = (235, 235, 235)
        trailing_color = (255, 200, 200)
    else:  # dark
        bg_color = (30, 30, 30)
        text_color = (212, 212, 212)
        gutter_bg = (37, 37, 38)
        gutter_fg = (110, 118, 129)
        ruler_fg = (78, 201, 176)
        ruler_bg = (24, 24, 24)
        grid_color = (45, 45, 45)
        trailing_color = (120, 40, 40)

    # Calculate content dimensions
    max_chars = max(len(l) for l in lines) if lines else 40
    # Ensure ruler covers at least 60 columns or content width
    ruler_chars = max(max_chars, 40)
    
    pad_x = 16
    pad_y = 16
    
    # Calculate gutter width
    if show_line_numbers:
        max_num = start_line_num + len(lines) - 1
        num_digits = max(len(str(max_num)), 2)
        gutter_w = (num_digits + 2) * char_w + 10
    else:
        gutter_w = 0
        
    ruler_lines_count = 2 if show_ruler else 0
    total_text_lines = len(lines) + ruler_lines_count
    
    content_w = ruler_chars * char_w
    img_w = pad_x + gutter_w + content_w + pad_x
    img_h = pad_y + (total_text_lines * line_h) + pad_y
    
    img = Image.new("RGB", (img_w, img_h), bg_color)
    draw = ImageDraw.Draw(img)
    
    # Optional alignment grid across character cells
    if show_grid:
        text_start_x = pad_x + gutter_w
        for c in range(ruler_chars + 1):
            gx = text_start_x + c * char_w
            draw.line([(gx, 0), (gx, img_h)], fill=grid_color, width=1)
        for r_idx in range(total_text_lines + 1):
            gy = pad_y + r_idx * line_h
            draw.line([(0, gy), (img_w, gy)], fill=grid_color, width=1)
            
    # Gutter background
    if show_line_numbers:
        draw.rectangle([(0, 0), (pad_x + gutter_w - 6, img_h)], fill=gutter_bg)
        draw.line([(pad_x + gutter_w - 6, 0), (pad_x + gutter_w - 6, img_h)], fill=gutter_fg, width=1)

    cur_y = pad_y
    text_x = pad_x + gutter_w

    # Render Monospaced Column Ruler
    if show_ruler:
        tens, ticks = build_ruler(ruler_chars)
        # Background bar for ruler
        draw.rectangle([(text_x - 4, cur_y - 2), (text_x + content_w + 4, cur_y + 2 * line_h)], fill=ruler_bg)
        
        # Ruler Line 1 (Tens)
        draw.text((text_x, cur_y), tens, font=font, fill=ruler_fg)
        cur_y += line_h
        # Ruler Line 2 (Ticks)
        draw.text((text_x, cur_y), ticks, font=font, fill=ruler_fg)
        cur_y += line_h

    # Render Text Lines
    for idx, raw_line in enumerate(lines):
        line_num = start_line_num + idx
        
        # Line number in gutter
        if show_line_numbers:
            num_str = f"{line_num:>{num_digits}} "
            draw.text((pad_x, cur_y), num_str, font=font, fill=gutter_fg)
            
        # Highlight trailing whitespace if present
        stripped = raw_line.rstrip()
        trailing_len = len(raw_line) - len(stripped)
        
        if highlight_trailing and trailing_len > 0:
            tx = text_x + len(stripped) * char_w
            tw = trailing_len * char_w
            draw.rectangle([(tx, cur_y + 2), (tx + tw, cur_y + line_h - 2)], fill=trailing_color)
            
        # Render text content
        draw.text((text_x, cur_y), raw_line, font=font, fill=text_color)
        cur_y += line_h

    # Ensure output directory exists
    out_path = Path(output_path)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    
    img.save(str(out_path), format="PNG")
    return str(out_path.resolve())


def main():
    parser = argparse.ArgumentParser(description="Render ASCII text blocks to PNG for visual inspection.")
    parser.add_argument("--file", "-f", help="Target markdown or text file path.")
    parser.add_argument("--start-line", "-s", type=int, default=1, help="1-indexed start line number.")
    parser.add_argument("--end-line", "-e", type=int, default=None, help="1-indexed end line number.")
    parser.add_argument("--stdin", action="store_true", help="Read text from stdin.")
    parser.add_argument("--text", "-t", help="Direct text input.")
    parser.add_argument("--output", "-o", help="Output PNG file path.")
    parser.add_argument("--font", help="Specific TrueType font path or filename.")
    parser.add_argument("--font-size", type=int, default=15, help="Font size in points (default: 15).")
    parser.add_argument("--theme", choices=["dark", "light"], default="dark", help="Color theme (default: dark).")
    parser.add_argument("--no-ruler", action="store_true", help="Disable column ruler.")
    parser.add_argument("--no-line-numbers", action="store_true", help="Disable line number gutter.")
    parser.add_argument("--grid", action="store_true", help="Draw character cell guide grid.")
    parser.add_argument("--no-highlight-spaces", action="store_true", help="Do not highlight trailing spaces.")

    args = parser.parse_args()

    lines = []
    start_line = 1

    if args.stdin:
        lines = sys.stdin.read().splitlines()
    elif args.text:
        lines = args.text.splitlines()
    elif args.file:
        file_path = Path(args.file)
        if not file_path.exists():
            print(f"Error: File not found: {args.file}", file=sys.stderr)
            sys.exit(1)
            
        with open(file_path, "r", encoding="utf-8", errors="replace") as f:
            all_lines = f.read().splitlines()
            
        start_line = max(1, args.start_line)
        end_line = args.end_line if args.end_line is not None else len(all_lines)
        lines = all_lines[start_line - 1 : end_line]
    else:
        print("Error: Must provide --file, --stdin, or --text", file=sys.stderr)
        sys.exit(1)

    if not lines:
        print("Warning: Input is empty, rendering placeholder.", file=sys.stderr)
        lines = ["(empty block)"]

    if not args.output:
        ts = datetime.datetime.now().strftime("%Y%m%d_%H%M%S")
        args.output = f".temp/ascii_renders/ascii_{ts}.png"

    output_path = render_ascii(
        lines=lines,
        output_path=args.output,
        start_line_num=start_line,
        show_ruler=not args.no_ruler,
        show_line_numbers=not args.no_line_numbers,
        show_grid=args.grid,
        highlight_trailing=not args.no_highlight_spaces,
        theme=args.theme,
        font_name=args.font,
        font_size=args.font_size,
    )

    print(f"Rendered {len(lines)} lines -> {output_path}")


if __name__ == "__main__":
    main()
