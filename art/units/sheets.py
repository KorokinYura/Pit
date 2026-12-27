"""Frames of solid's canvas as a sheet: trimmed, packed, each picture stored once, and the text of a manifest."""
import json

import numpy as np

import solid

PIXELS_PER_UNIT = 64     # one pixel is one art pixel
WIDTH, PAD = 1024, 2     # of a sheet, and between its frames


def trimmed(color):
    """(pixels, columns from the pivot to the left edge, rows from the pivot down to the lower edge); a clear pixel for an empty frame."""
    rows, columns = np.where(color[..., 3].any(1))[0], np.where(color[..., 3].any(0))[0]
    if not len(rows):
        return np.zeros((1, 1, 4), np.uint8), 0, 0
    top, bottom, left, right = rows[0], rows[-1] + 1, columns[0], columns[-1] + 1
    return color[top:bottom, left:right], int(left) - solid.WIDTH // 2, int(bottom) - (solid.HEIGHT - solid.FOOT)


def _laid_out(pictures):
    """Rows of pictures, the tallest first: the sheet and the place (x, y from the top) of each."""
    places, x, y, row = [None] * len(pictures), 0, 0, 0
    for i in sorted(range(len(pictures)), key=lambda i: (-pictures[i].shape[0], -pictures[i].shape[1], i)):
        height, width = pictures[i].shape[:2]
        if x + width > WIDTH:
            x, y, row = 0, y + row + PAD, 0
        places[i] = x, y
        x, row = x + width + PAD, max(row, height)
    sheet = np.zeros((y + row, WIDTH, 4), np.uint8)
    for picture, (x, y) in zip(pictures, places):
        sheet[y:y + picture.shape[0], x:x + picture.shape[1]] = picture
    return sheet, places


def packed(frames):
    """The sheet of the frames ({name: trimmed frame}), its sprites for the manifest, and which sprite shows each frame: {name: index}.

    A sprite is a picture stored in the sheet: a rectangle counted from the lower left corner, and the pivot (the ground between
    the feet) in pixels from the rectangle's lower left corner, often outside it. It is named after the first frame that shows it.
    """
    pictures, names, index_of, stored = [], [], {}, {}
    for name, frame in frames.items():
        key = frame[0].shape, frame[0].tobytes(), *frame[1:]
        if key not in stored:
            stored[key] = len(pictures)
            pictures.append(frame)
            names.append(name)
        index_of[name] = stored[key]
    sheet, places = _laid_out([pixels for pixels, _, _ in pictures])
    sprites = []
    for name, (pixels, left, below), (x, y) in zip(names, pictures, places):
        height, width = pixels.shape[:2]
        sprites.append({"name": name, "rect": [x, sheet.shape[0] - y - height, width, height], "pivot": [-left, below]})
    return sheet, sprites, index_of


def unpacked(sheet, sprite):
    """A sprite of the sheet back on the whole canvas."""
    canvas = np.zeros((solid.HEIGHT, solid.WIDTH, 4), np.uint8)
    (x, y, width, height), (left, below) = sprite["rect"], sprite["pivot"]
    top = sheet.shape[0] - y - height
    column, row = solid.WIDTH // 2 - left, solid.HEIGHT - solid.FOOT + below
    canvas[row - height:row, column:column + width] = sheet[top:top + height, x:x + width]
    return canvas


def manifest_text(manifest):
    """One line for each sprite and clip, so that the file can be read and compared."""
    def written(value, depth):
        flat = json.dumps(value)
        if len(flat) < 140 or not isinstance(value, (dict, list)):
            return flat
        inner, outer = "\n" + " " * (depth + 1), "\n" + " " * depth
        if isinstance(value, dict):
            return "{" + inner + ("," + inner).join(f"{json.dumps(key)}: {written(v, depth + 1)}" for key, v in value.items()) + outer + "}"
        return "[" + inner + ("," + inner).join(written(v, depth + 1) for v in value) + outer + "]"
    return written(manifest, 0) + "\n"
