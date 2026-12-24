/* Popcorn Match for Jellyfin 12 – web interface.
 * Loaded into jellyfin-web (browser, Jellyfin for iOS / Android). No dependencies. */
(function () {
  'use strict';
  if (window.__popcornMatchLoaded) return;
  window.__popcornMatchLoaded = true;

  // Emergency switch, per device: open Jellyfin with ?popcornmatch=off to turn Popcorn Match
  // off on this phone or browser, ?popcornmatch=on to turn it back on.
  try {
    var sw = /[?&]popcornmatch=(off|on)\b/i.exec(location.hash + location.search);
    if (sw) localStorage.setItem('pm-off', sw[1].toLowerCase() === 'off' ? '1' : '0');
    if (localStorage.getItem('pm-off') === '1' && document.documentElement.getAttribute('data-pm-guest') !== '1') return;
  } catch (e) { /* storage blocked: keep going */ }

  /* ---- QR Code Generator for JavaScript, qrcode-generator 2.0.4 (MIT), embedded unchanged ---- */
//---------------------------------------------------------------------
//
// QR Code Generator for JavaScript
//
// Copyright (c) 2009 Kazuhiko Arase
//
// URL: http://www.d-project.com/
//
// Licensed under the MIT license:
//  http://www.opensource.org/licenses/mit-license.php
//
// The word 'QR Code' is registered trademark of
// DENSO WAVE INCORPORATED
//  http://www.denso-wave.com/qrcode/faqpatent-e.html
//
//---------------------------------------------------------------------

var qrcode = function() {

  //---------------------------------------------------------------------
  // qrcode
  //---------------------------------------------------------------------

  /**
   * qrcode
   * @param typeNumber 1 to 40
   * @param errorCorrectionLevel 'L','M','Q','H'
   */
  var qrcode = function(typeNumber, errorCorrectionLevel) {

    var PAD0 = 0xEC;
    var PAD1 = 0x11;

    var _typeNumber = typeNumber;
    var _errorCorrectionLevel = QRErrorCorrectionLevel[errorCorrectionLevel];
    var _modules = null;
    var _moduleCount = 0;
    var _dataCache = null;
    var _dataList = [];

    var _this = {};

    var makeImpl = function(test, maskPattern) {

      _moduleCount = _typeNumber * 4 + 17;
      _modules = function(moduleCount) {
        var modules = new Array(moduleCount);
        for (var row = 0; row < moduleCount; row += 1) {
          modules[row] = new Array(moduleCount);
          for (var col = 0; col < moduleCount; col += 1) {
            modules[row][col] = null;
          }
        }
        return modules;
      }(_moduleCount);

      setupPositionProbePattern(0, 0);
      setupPositionProbePattern(_moduleCount - 7, 0);
      setupPositionProbePattern(0, _moduleCount - 7);
      setupPositionAdjustPattern();
      setupTimingPattern();
      setupTypeInfo(test, maskPattern);

      if (_typeNumber >= 7) {
        setupTypeNumber(test);
      }

      if (_dataCache == null) {
        _dataCache = createData(_typeNumber, _errorCorrectionLevel, _dataList);
      }

      mapData(_dataCache, maskPattern);
    };

    var setupPositionProbePattern = function(row, col) {

      for (var r = -1; r <= 7; r += 1) {

        if (row + r <= -1 || _moduleCount <= row + r) continue;

        for (var c = -1; c <= 7; c += 1) {

          if (col + c <= -1 || _moduleCount <= col + c) continue;

          if ( (0 <= r && r <= 6 && (c == 0 || c == 6) )
              || (0 <= c && c <= 6 && (r == 0 || r == 6) )
              || (2 <= r && r <= 4 && 2 <= c && c <= 4) ) {
            _modules[row + r][col + c] = true;
          } else {
            _modules[row + r][col + c] = false;
          }
        }
      }
    };

    var getBestMaskPattern = function() {

      var minLostPoint = 0;
      var pattern = 0;

      for (var i = 0; i < 8; i += 1) {

        makeImpl(true, i);

        var lostPoint = QRUtil.getLostPoint(_this);

        if (i == 0 || minLostPoint > lostPoint) {
          minLostPoint = lostPoint;
          pattern = i;
        }
      }

      return pattern;
    };

    var setupTimingPattern = function() {

      for (var r = 8; r < _moduleCount - 8; r += 1) {
        if (_modules[r][6] != null) {
          continue;
        }
        _modules[r][6] = (r % 2 == 0);
      }

      for (var c = 8; c < _moduleCount - 8; c += 1) {
        if (_modules[6][c] != null) {
          continue;
        }
        _modules[6][c] = (c % 2 == 0);
      }
    };

    var setupPositionAdjustPattern = function() {

      var pos = QRUtil.getPatternPosition(_typeNumber);

      for (var i = 0; i < pos.length; i += 1) {

        for (var j = 0; j < pos.length; j += 1) {

          var row = pos[i];
          var col = pos[j];

          if (_modules[row][col] != null) {
            continue;
          }

          for (var r = -2; r <= 2; r += 1) {

            for (var c = -2; c <= 2; c += 1) {

              if (r == -2 || r == 2 || c == -2 || c == 2
                  || (r == 0 && c == 0) ) {
                _modules[row + r][col + c] = true;
              } else {
                _modules[row + r][col + c] = false;
              }
            }
          }
        }
      }
    };

    var setupTypeNumber = function(test) {

      var bits = QRUtil.getBCHTypeNumber(_typeNumber);

      for (var i = 0; i < 18; i += 1) {
        var mod = (!test && ( (bits >> i) & 1) == 1);
        _modules[Math.floor(i / 3)][i % 3 + _moduleCount - 8 - 3] = mod;
      }

      for (var i = 0; i < 18; i += 1) {
        var mod = (!test && ( (bits >> i) & 1) == 1);
        _modules[i % 3 + _moduleCount - 8 - 3][Math.floor(i / 3)] = mod;
      }
    };

    var setupTypeInfo = function(test, maskPattern) {

      var data = (_errorCorrectionLevel << 3) | maskPattern;
      var bits = QRUtil.getBCHTypeInfo(data);

      // vertical
      for (var i = 0; i < 15; i += 1) {

        var mod = (!test && ( (bits >> i) & 1) == 1);

        if (i < 6) {
          _modules[i][8] = mod;
        } else if (i < 8) {
          _modules[i + 1][8] = mod;
        } else {
          _modules[_moduleCount - 15 + i][8] = mod;
        }
      }

      // horizontal
      for (var i = 0; i < 15; i += 1) {

        var mod = (!test && ( (bits >> i) & 1) == 1);

        if (i < 8) {
          _modules[8][_moduleCount - i - 1] = mod;
        } else if (i < 9) {
          _modules[8][15 - i - 1 + 1] = mod;
        } else {
          _modules[8][15 - i - 1] = mod;
        }
      }

      // fixed module
      _modules[_moduleCount - 8][8] = (!test);
    };

    var mapData = function(data, maskPattern) {

      var inc = -1;
      var row = _moduleCount - 1;
      var bitIndex = 7;
      var byteIndex = 0;
      var maskFunc = QRUtil.getMaskFunction(maskPattern);

      for (var col = _moduleCount - 1; col > 0; col -= 2) {

        if (col == 6) col -= 1;

        while (true) {

          for (var c = 0; c < 2; c += 1) {

            if (_modules[row][col - c] == null) {

              var dark = false;

              if (byteIndex < data.length) {
                dark = ( ( (data[byteIndex] >>> bitIndex) & 1) == 1);
              }

              var mask = maskFunc(row, col - c);

              if (mask) {
                dark = !dark;
              }

              _modules[row][col - c] = dark;
              bitIndex -= 1;

              if (bitIndex == -1) {
                byteIndex += 1;
                bitIndex = 7;
              }
            }
          }

          row += inc;

          if (row < 0 || _moduleCount <= row) {
            row -= inc;
            inc = -inc;
            break;
          }
        }
      }
    };

    var createBytes = function(buffer, rsBlocks) {

      var offset = 0;

      var maxDcCount = 0;
      var maxEcCount = 0;

      var dcdata = new Array(rsBlocks.length);
      var ecdata = new Array(rsBlocks.length);

      for (var r = 0; r < rsBlocks.length; r += 1) {

        var dcCount = rsBlocks[r].dataCount;
        var ecCount = rsBlocks[r].totalCount - dcCount;

        maxDcCount = Math.max(maxDcCount, dcCount);
        maxEcCount = Math.max(maxEcCount, ecCount);

        dcdata[r] = new Array(dcCount);

        for (var i = 0; i < dcdata[r].length; i += 1) {
          dcdata[r][i] = 0xff & buffer.getBuffer()[i + offset];
        }
        offset += dcCount;

        var rsPoly = QRUtil.getErrorCorrectPolynomial(ecCount);
        var rawPoly = qrPolynomial(dcdata[r], rsPoly.getLength() - 1);

        var modPoly = rawPoly.mod(rsPoly);
        ecdata[r] = new Array(rsPoly.getLength() - 1);
        for (var i = 0; i < ecdata[r].length; i += 1) {
          var modIndex = i + modPoly.getLength() - ecdata[r].length;
          ecdata[r][i] = (modIndex >= 0)? modPoly.getAt(modIndex) : 0;
        }
      }

      var totalCodeCount = 0;
      for (var i = 0; i < rsBlocks.length; i += 1) {
        totalCodeCount += rsBlocks[i].totalCount;
      }

      var data = new Array(totalCodeCount);
      var index = 0;

      for (var i = 0; i < maxDcCount; i += 1) {
        for (var r = 0; r < rsBlocks.length; r += 1) {
          if (i < dcdata[r].length) {
            data[index] = dcdata[r][i];
            index += 1;
          }
        }
      }

      for (var i = 0; i < maxEcCount; i += 1) {
        for (var r = 0; r < rsBlocks.length; r += 1) {
          if (i < ecdata[r].length) {
            data[index] = ecdata[r][i];
            index += 1;
          }
        }
      }

      return data;
    };

    var createData = function(typeNumber, errorCorrectionLevel, dataList) {

      var rsBlocks = QRRSBlock.getRSBlocks(typeNumber, errorCorrectionLevel);

      var buffer = qrBitBuffer();

      for (var i = 0; i < dataList.length; i += 1) {
        var data = dataList[i];
        buffer.put(data.getMode(), 4);
        buffer.put(data.getLength(), QRUtil.getLengthInBits(data.getMode(), typeNumber) );
        data.write(buffer);
      }

      // calc num max data.
      var totalDataCount = 0;
      for (var i = 0; i < rsBlocks.length; i += 1) {
        totalDataCount += rsBlocks[i].dataCount;
      }

      if (buffer.getLengthInBits() > totalDataCount * 8) {
        throw 'code length overflow. ('
          + buffer.getLengthInBits()
          + '>'
          + totalDataCount * 8
          + ')';
      }

      // end code
      if (buffer.getLengthInBits() + 4 <= totalDataCount * 8) {
        buffer.put(0, 4);
      }

      // padding
      while (buffer.getLengthInBits() % 8 != 0) {
        buffer.putBit(false);
      }

      // padding
      while (true) {

        if (buffer.getLengthInBits() >= totalDataCount * 8) {
          break;
        }
        buffer.put(PAD0, 8);

        if (buffer.getLengthInBits() >= totalDataCount * 8) {
          break;
        }
        buffer.put(PAD1, 8);
      }

      return createBytes(buffer, rsBlocks);
    };

    _this.addData = function(data, mode) {

      mode = mode || 'Byte';

      var newData = null;

      switch(mode) {
      case 'Numeric' :
        newData = qrNumber(data);
        break;
      case 'Alphanumeric' :
        newData = qrAlphaNum(data);
        break;
      case 'Byte' :
        newData = qr8BitByte(data);
        break;
      case 'Kanji' :
        newData = qrKanji(data);
        break;
      default :
        throw 'mode:' + mode;
      }

      _dataList.push(newData);
      _dataCache = null;
    };

    _this.isDark = function(row, col) {
      if (row < 0 || _moduleCount <= row || col < 0 || _moduleCount <= col) {
        throw row + ',' + col;
      }
      return _modules[row][col];
    };

    _this.getModuleCount = function() {
      return _moduleCount;
    };

    _this.make = function() {
      if (_typeNumber < 1) {
        var typeNumber = 1;

        for (; typeNumber < 40; typeNumber++) {
          var rsBlocks = QRRSBlock.getRSBlocks(typeNumber, _errorCorrectionLevel);
          var buffer = qrBitBuffer();

          for (var i = 0; i < _dataList.length; i++) {
            var data = _dataList[i];
            buffer.put(data.getMode(), 4);
            buffer.put(data.getLength(), QRUtil.getLengthInBits(data.getMode(), typeNumber) );
            data.write(buffer);
          }

          var totalDataCount = 0;
          for (var i = 0; i < rsBlocks.length; i++) {
            totalDataCount += rsBlocks[i].dataCount;
          }

          if (buffer.getLengthInBits() <= totalDataCount * 8) {
            break;
          }
        }

        _typeNumber = typeNumber;
      }

      makeImpl(false, getBestMaskPattern() );
    };

    _this.createTableTag = function(cellSize, margin) {

      cellSize = cellSize || 2;
      margin = (typeof margin == 'undefined')? cellSize * 4 : margin;

      var qrHtml = '';

      qrHtml += '<table style="';
      qrHtml += ' border-width: 0px; border-style: none;';
      qrHtml += ' border-collapse: collapse;';
      qrHtml += ' padding: 0px; margin: ' + margin + 'px;';
      qrHtml += '">';
      qrHtml += '<tbody>';

      for (var r = 0; r < _this.getModuleCount(); r += 1) {

        qrHtml += '<tr>';

        for (var c = 0; c < _this.getModuleCount(); c += 1) {
          qrHtml += '<td style="';
          qrHtml += ' border-width: 0px; border-style: none;';
          qrHtml += ' border-collapse: collapse;';
          qrHtml += ' padding: 0px; margin: 0px;';
          qrHtml += ' width: ' + cellSize + 'px;';
          qrHtml += ' height: ' + cellSize + 'px;';
          qrHtml += ' background-color: ';
          qrHtml += _this.isDark(r, c)? '#000000' : '#ffffff';
          qrHtml += ';';
          qrHtml += '"/>';
        }

        qrHtml += '</tr>';
      }

      qrHtml += '</tbody>';
      qrHtml += '</table>';

      return qrHtml;
    };

    _this.createSvgTag = function(cellSize, margin, alt, title) {

      var opts = {};
      if (typeof arguments[0] == 'object') {
        // Called by options.
        opts = arguments[0];
        // overwrite cellSize and margin.
        cellSize = opts.cellSize;
        margin = opts.margin;
        alt = opts.alt;
        title = opts.title;
      }

      cellSize = cellSize || 2;
      margin = (typeof margin == 'undefined')? cellSize * 4 : margin;

      // Compose alt property surrogate
      alt = (typeof alt === 'string') ? {text: alt} : alt || {};
      alt.text = alt.text || null;
      alt.id = (alt.text) ? alt.id || 'qrcode-description' : null;

      // Compose title property surrogate
      title = (typeof title === 'string') ? {text: title} : title || {};
      title.text = title.text || null;
      title.id = (title.text) ? title.id || 'qrcode-title' : null;

      var size = _this.getModuleCount() * cellSize + margin * 2;
      var c, mc, r, mr, qrSvg='', rect;

      rect = 'l' + cellSize + ',0 0,' + cellSize +
        ' -' + cellSize + ',0 0,-' + cellSize + 'z ';

      qrSvg += '<svg version="1.1" xmlns="http://www.w3.org/2000/svg"';
      qrSvg += !opts.scalable ? ' width="' + size + 'px" height="' + size + 'px"' : '';
      qrSvg += ' viewBox="0 0 ' + size + ' ' + size + '" ';
      qrSvg += ' preserveAspectRatio="xMinYMin meet"';
      qrSvg += (title.text || alt.text) ? ' role="img" aria-labelledby="' +
          escapeXml([title.id, alt.id].join(' ').trim() ) + '"' : '';
      qrSvg += '>';
      qrSvg += (title.text) ? '<title id="' + escapeXml(title.id) + '">' +
          escapeXml(title.text) + '</title>' : '';
      qrSvg += (alt.text) ? '<description id="' + escapeXml(alt.id) + '">' +
          escapeXml(alt.text) + '</description>' : '';
      qrSvg += '<rect width="100%" height="100%" fill="white" cx="0" cy="0"/>';
      qrSvg += '<path d="';

      for (r = 0; r < _this.getModuleCount(); r += 1) {
        mr = r * cellSize + margin;
        for (c = 0; c < _this.getModuleCount(); c += 1) {
          if (_this.isDark(r, c) ) {
            mc = c*cellSize+margin;
            qrSvg += 'M' + mc + ',' + mr + rect;
          }
        }
      }

      qrSvg += '" stroke="transparent" fill="black"/>';
      qrSvg += '</svg>';

      return qrSvg;
    };

    _this.createDataURL = function(cellSize, margin) {

      cellSize = cellSize || 2;
      margin = (typeof margin == 'undefined')? cellSize * 4 : margin;

      var size = _this.getModuleCount() * cellSize + margin * 2;
      var min = margin;
      var max = size - margin;

      return createDataURL(size, size, function(x, y) {
        if (min <= x && x < max && min <= y && y < max) {
          var c = Math.floor( (x - min) / cellSize);
          var r = Math.floor( (y - min) / cellSize);
          return _this.isDark(r, c)? 0 : 1;
        } else {
          return 1;
        }
      } );
    };

    _this.createImgTag = function(cellSize, margin, alt) {

      cellSize = cellSize || 2;
      margin = (typeof margin == 'undefined')? cellSize * 4 : margin;

      var size = _this.getModuleCount() * cellSize + margin * 2;

      var img = '';
      img += '<img';
      img += '\u0020src="';
      img += _this.createDataURL(cellSize, margin);
      img += '"';
      img += '\u0020width="';
      img += size;
      img += '"';
      img += '\u0020height="';
      img += size;
      img += '"';
      if (alt) {
        img += '\u0020alt="';
        img += escapeXml(alt);
        img += '"';
      }
      img += '/>';

      return img;
    };

    var escapeXml = function(s) {
      var escaped = '';
      for (var i = 0; i < s.length; i += 1) {
        var c = s.charAt(i);
        switch(c) {
        case '<': escaped += '&lt;'; break;
        case '>': escaped += '&gt;'; break;
        case '&': escaped += '&amp;'; break;
        case '"': escaped += '&quot;'; break;
        default : escaped += c; break;
        }
      }
      return escaped;
    };

    var _createHalfASCII = function(margin) {
      var cellSize = 1;
      margin = (typeof margin == 'undefined')? cellSize * 2 : margin;

      var size = _this.getModuleCount() * cellSize + margin * 2;
      var min = margin;
      var max = size - margin;

      var y, x, r1, r2, p;

      var blocks = {
        '██': '█',
        '█ ': '▀',
        ' █': '▄',
        '  ': ' '
      };

      var blocksLastLineNoMargin = {
        '██': '▀',
        '█ ': '▀',
        ' █': ' ',
        '  ': ' '
      };

      var ascii = '';
      for (y = 0; y < size; y += 2) {
        r1 = Math.floor((y - min) / cellSize);
        r2 = Math.floor((y + 1 - min) / cellSize);
        for (x = 0; x < size; x += 1) {
          p = '█';

          if (min <= x && x < max && min <= y && y < max && _this.isDark(r1, Math.floor((x - min) / cellSize))) {
            p = ' ';
          }

          if (min <= x && x < max && min <= y+1 && y+1 < max && _this.isDark(r2, Math.floor((x - min) / cellSize))) {
            p += ' ';
          }
          else {
            p += '█';
          }

          // Output 2 characters per pixel, to create full square. 1 character per pixels gives only half width of square.
          ascii += (margin < 1 && y+1 >= max) ? blocksLastLineNoMargin[p] : blocks[p];
        }

        ascii += '\n';
      }

      if (size % 2 && margin > 0) {
        return ascii.substring(0, ascii.length - size - 1) + Array(size+1).join('▀');
      }

      return ascii.substring(0, ascii.length-1);
    };

    _this.createASCII = function(cellSize, margin) {
      cellSize = cellSize || 1;

      if (cellSize < 2) {
        return _createHalfASCII(margin);
      }

      cellSize -= 1;
      margin = (typeof margin == 'undefined')? cellSize * 2 : margin;

      var size = _this.getModuleCount() * cellSize + margin * 2;
      var min = margin;
      var max = size - margin;

      var y, x, r, p;

      var white = Array(cellSize+1).join('██');
      var black = Array(cellSize+1).join('  ');

      var ascii = '';
      var line = '';
      for (y = 0; y < size; y += 1) {
        r = Math.floor( (y - min) / cellSize);
        line = '';
        for (x = 0; x < size; x += 1) {
          p = 1;

          if (min <= x && x < max && min <= y && y < max && _this.isDark(r, Math.floor((x - min) / cellSize))) {
            p = 0;
          }

          // Output 2 characters per pixel, to create full square. 1 character per pixels gives only half width of square.
          line += p ? white : black;
        }

        for (r = 0; r < cellSize; r += 1) {
          ascii += line + '\n';
        }
      }

      return ascii.substring(0, ascii.length-1);
    };

    _this.renderTo2dContext = function(context, cellSize) {
      cellSize = cellSize || 2;
      var length = _this.getModuleCount();
      for (var row = 0; row < length; row++) {
        for (var col = 0; col < length; col++) {
          context.fillStyle = _this.isDark(row, col) ? 'black' : 'white';
          context.fillRect(col * cellSize, row * cellSize, cellSize, cellSize);
        }
      }
    }

    return _this;
  };

  //---------------------------------------------------------------------
  // qrcode.stringToBytes
  //---------------------------------------------------------------------

  qrcode.stringToBytesFuncs = {
    'default' : function(s) {
      var bytes = [];
      for (var i = 0; i < s.length; i += 1) {
        var c = s.charCodeAt(i);
        bytes.push(c & 0xff);
      }
      return bytes;
    }
  };

  qrcode.stringToBytes = qrcode.stringToBytesFuncs['default'];

  //---------------------------------------------------------------------
  // qrcode.createStringToBytes
  //---------------------------------------------------------------------

  /**
   * @param unicodeData base64 string of byte array.
   * [16bit Unicode],[16bit Bytes], ...
   * @param numChars
   */
  qrcode.createStringToBytes = function(unicodeData, numChars) {

    // create conversion map.

    var unicodeMap = function() {

      var bin = base64DecodeInputStream(unicodeData);
      var read = function() {
        var b = bin.read();
        if (b == -1) throw 'eof';
        return b;
      };

      var count = 0;
      var unicodeMap = {};
      while (true) {
        var b0 = bin.read();
        if (b0 == -1) break;
        var b1 = read();
        var b2 = read();
        var b3 = read();
        var k = String.fromCharCode( (b0 << 8) | b1);
        var v = (b2 << 8) | b3;
        unicodeMap[k] = v;
        count += 1;
      }
      if (count != numChars) {
        throw count + ' != ' + numChars;
      }

      return unicodeMap;
    }();

    var unknownChar = '?'.charCodeAt(0);

    return function(s) {
      var bytes = [];
      for (var i = 0; i < s.length; i += 1) {
        var c = s.charCodeAt(i);
        if (c < 128) {
          bytes.push(c);
        } else {
          var b = unicodeMap[s.charAt(i)];
          if (typeof b == 'number') {
            if ( (b & 0xff) == b) {
              // 1byte
              bytes.push(b);
            } else {
              // 2bytes
              bytes.push(b >>> 8);
              bytes.push(b & 0xff);
            }
          } else {
            bytes.push(unknownChar);
          }
        }
      }
      return bytes;
    };
  };

  //---------------------------------------------------------------------
  // QRMode
  //---------------------------------------------------------------------

  var QRMode = {
    MODE_NUMBER :    1 << 0,
    MODE_ALPHA_NUM : 1 << 1,
    MODE_8BIT_BYTE : 1 << 2,
    MODE_KANJI :     1 << 3
  };

  //---------------------------------------------------------------------
  // QRErrorCorrectionLevel
  //---------------------------------------------------------------------

  var QRErrorCorrectionLevel = {
    L : 1,
    M : 0,
    Q : 3,
    H : 2
  };

  //---------------------------------------------------------------------
  // QRMaskPattern
  //---------------------------------------------------------------------

  var QRMaskPattern = {
    PATTERN000 : 0,
    PATTERN001 : 1,
    PATTERN010 : 2,
    PATTERN011 : 3,
    PATTERN100 : 4,
    PATTERN101 : 5,
    PATTERN110 : 6,
    PATTERN111 : 7
  };

  //---------------------------------------------------------------------
  // QRUtil
  //---------------------------------------------------------------------

  var QRUtil = function() {

    var PATTERN_POSITION_TABLE = [
      [],
      [6, 18],
      [6, 22],
      [6, 26],
      [6, 30],
      [6, 34],
      [6, 22, 38],
      [6, 24, 42],
      [6, 26, 46],
      [6, 28, 50],
      [6, 30, 54],
      [6, 32, 58],
      [6, 34, 62],
      [6, 26, 46, 66],
      [6, 26, 48, 70],
      [6, 26, 50, 74],
      [6, 30, 54, 78],
      [6, 30, 56, 82],
      [6, 30, 58, 86],
      [6, 34, 62, 90],
      [6, 28, 50, 72, 94],
      [6, 26, 50, 74, 98],
      [6, 30, 54, 78, 102],
      [6, 28, 54, 80, 106],
      [6, 32, 58, 84, 110],
      [6, 30, 58, 86, 114],
      [6, 34, 62, 90, 118],
      [6, 26, 50, 74, 98, 122],
      [6, 30, 54, 78, 102, 126],
      [6, 26, 52, 78, 104, 130],
      [6, 30, 56, 82, 108, 134],
      [6, 34, 60, 86, 112, 138],
      [6, 30, 58, 86, 114, 142],
      [6, 34, 62, 90, 118, 146],
      [6, 30, 54, 78, 102, 126, 150],
      [6, 24, 50, 76, 102, 128, 154],
      [6, 28, 54, 80, 106, 132, 158],
      [6, 32, 58, 84, 110, 136, 162],
      [6, 26, 54, 82, 110, 138, 166],
      [6, 30, 58, 86, 114, 142, 170]
    ];
    var G15 = (1 << 10) | (1 << 8) | (1 << 5) | (1 << 4) | (1 << 2) | (1 << 1) | (1 << 0);
    var G18 = (1 << 12) | (1 << 11) | (1 << 10) | (1 << 9) | (1 << 8) | (1 << 5) | (1 << 2) | (1 << 0);
    var G15_MASK = (1 << 14) | (1 << 12) | (1 << 10) | (1 << 4) | (1 << 1);

    var _this = {};

    var getBCHDigit = function(data) {
      var digit = 0;
      while (data != 0) {
        digit += 1;
        data >>>= 1;
      }
      return digit;
    };

    _this.getBCHTypeInfo = function(data) {
      var d = data << 10;
      while (getBCHDigit(d) - getBCHDigit(G15) >= 0) {
        d ^= (G15 << (getBCHDigit(d) - getBCHDigit(G15) ) );
      }
      return ( (data << 10) | d) ^ G15_MASK;
    };

    _this.getBCHTypeNumber = function(data) {
      var d = data << 12;
      while (getBCHDigit(d) - getBCHDigit(G18) >= 0) {
        d ^= (G18 << (getBCHDigit(d) - getBCHDigit(G18) ) );
      }
      return (data << 12) | d;
    };

    _this.getPatternPosition = function(typeNumber) {
      return PATTERN_POSITION_TABLE[typeNumber - 1];
    };

    _this.getMaskFunction = function(maskPattern) {

      switch (maskPattern) {

      case QRMaskPattern.PATTERN000 :
        return function(i, j) { return (i + j) % 2 == 0; };
      case QRMaskPattern.PATTERN001 :
        return function(i, j) { return i % 2 == 0; };
      case QRMaskPattern.PATTERN010 :
        return function(i, j) { return j % 3 == 0; };
      case QRMaskPattern.PATTERN011 :
        return function(i, j) { return (i + j) % 3 == 0; };
      case QRMaskPattern.PATTERN100 :
        return function(i, j) { return (Math.floor(i / 2) + Math.floor(j / 3) ) % 2 == 0; };
      case QRMaskPattern.PATTERN101 :
        return function(i, j) { return (i * j) % 2 + (i * j) % 3 == 0; };
      case QRMaskPattern.PATTERN110 :
        return function(i, j) { return ( (i * j) % 2 + (i * j) % 3) % 2 == 0; };
      case QRMaskPattern.PATTERN111 :
        return function(i, j) { return ( (i * j) % 3 + (i + j) % 2) % 2 == 0; };

      default :
        throw 'bad maskPattern:' + maskPattern;
      }
    };

    _this.getErrorCorrectPolynomial = function(errorCorrectLength) {
      var a = qrPolynomial([1], 0);
      for (var i = 0; i < errorCorrectLength; i += 1) {
        a = a.multiply(qrPolynomial([1, QRMath.gexp(i)], 0) );
      }
      return a;
    };

    _this.getLengthInBits = function(mode, type) {

      if (1 <= type && type < 10) {

        // 1 - 9

        switch(mode) {
        case QRMode.MODE_NUMBER    : return 10;
        case QRMode.MODE_ALPHA_NUM : return 9;
        case QRMode.MODE_8BIT_BYTE : return 8;
        case QRMode.MODE_KANJI     : return 8;
        default :
          throw 'mode:' + mode;
        }

      } else if (type < 27) {

        // 10 - 26

        switch(mode) {
        case QRMode.MODE_NUMBER    : return 12;
        case QRMode.MODE_ALPHA_NUM : return 11;
        case QRMode.MODE_8BIT_BYTE : return 16;
        case QRMode.MODE_KANJI     : return 10;
        default :
          throw 'mode:' + mode;
        }

      } else if (type < 41) {

        // 27 - 40

        switch(mode) {
        case QRMode.MODE_NUMBER    : return 14;
        case QRMode.MODE_ALPHA_NUM : return 13;
        case QRMode.MODE_8BIT_BYTE : return 16;
        case QRMode.MODE_KANJI     : return 12;
        default :
          throw 'mode:' + mode;
        }

      } else {
        throw 'type:' + type;
      }
    };

    _this.getLostPoint = function(qrcode) {

      var moduleCount = qrcode.getModuleCount();

      var lostPoint = 0;

      // LEVEL1

      for (var row = 0; row < moduleCount; row += 1) {
        for (var col = 0; col < moduleCount; col += 1) {

          var sameCount = 0;
          var dark = qrcode.isDark(row, col);

          for (var r = -1; r <= 1; r += 1) {

            if (row + r < 0 || moduleCount <= row + r) {
              continue;
            }

            for (var c = -1; c <= 1; c += 1) {

              if (col + c < 0 || moduleCount <= col + c) {
                continue;
              }

              if (r == 0 && c == 0) {
                continue;
              }

              if (dark == qrcode.isDark(row + r, col + c) ) {
                sameCount += 1;
              }
            }
          }

          if (sameCount > 5) {
            lostPoint += (3 + sameCount - 5);
          }
        }
      };

      // LEVEL2

      for (var row = 0; row < moduleCount - 1; row += 1) {
        for (var col = 0; col < moduleCount - 1; col += 1) {
          var count = 0;
          if (qrcode.isDark(row, col) ) count += 1;
          if (qrcode.isDark(row + 1, col) ) count += 1;
          if (qrcode.isDark(row, col + 1) ) count += 1;
          if (qrcode.isDark(row + 1, col + 1) ) count += 1;
          if (count == 0 || count == 4) {
            lostPoint += 3;
          }
        }
      }

      // LEVEL3

      for (var row = 0; row < moduleCount; row += 1) {
        for (var col = 0; col < moduleCount - 6; col += 1) {
          if (qrcode.isDark(row, col)
              && !qrcode.isDark(row, col + 1)
              &&  qrcode.isDark(row, col + 2)
              &&  qrcode.isDark(row, col + 3)
              &&  qrcode.isDark(row, col + 4)
              && !qrcode.isDark(row, col + 5)
              &&  qrcode.isDark(row, col + 6) ) {
            lostPoint += 40;
          }
        }
      }

      for (var col = 0; col < moduleCount; col += 1) {
        for (var row = 0; row < moduleCount - 6; row += 1) {
          if (qrcode.isDark(row, col)
              && !qrcode.isDark(row + 1, col)
              &&  qrcode.isDark(row + 2, col)
              &&  qrcode.isDark(row + 3, col)
              &&  qrcode.isDark(row + 4, col)
              && !qrcode.isDark(row + 5, col)
              &&  qrcode.isDark(row + 6, col) ) {
            lostPoint += 40;
          }
        }
      }

      // LEVEL4

      var darkCount = 0;

      for (var col = 0; col < moduleCount; col += 1) {
        for (var row = 0; row < moduleCount; row += 1) {
          if (qrcode.isDark(row, col) ) {
            darkCount += 1;
          }
        }
      }

      var ratio = Math.abs(100 * darkCount / moduleCount / moduleCount - 50) / 5;
      lostPoint += ratio * 10;

      return lostPoint;
    };

    return _this;
  }();

  //---------------------------------------------------------------------
  // QRMath
  //---------------------------------------------------------------------

  var QRMath = function() {

    var EXP_TABLE = new Array(256);
    var LOG_TABLE = new Array(256);

    // initialize tables
    for (var i = 0; i < 8; i += 1) {
      EXP_TABLE[i] = 1 << i;
    }
    for (var i = 8; i < 256; i += 1) {
      EXP_TABLE[i] = EXP_TABLE[i - 4]
        ^ EXP_TABLE[i - 5]
        ^ EXP_TABLE[i - 6]
        ^ EXP_TABLE[i - 8];
    }
    for (var i = 0; i < 255; i += 1) {
      LOG_TABLE[EXP_TABLE[i] ] = i;
    }

    var _this = {};

    _this.glog = function(n) {

      if (n < 1) {
        throw 'glog(' + n + ')';
      }

      return LOG_TABLE[n];
    };

    _this.gexp = function(n) {

      while (n < 0) {
        n += 255;
      }

      while (n >= 256) {
        n -= 255;
      }

      return EXP_TABLE[n];
    };

    return _this;
  }();

  //---------------------------------------------------------------------
  // qrPolynomial
  //---------------------------------------------------------------------

  function qrPolynomial(num, shift) {

    if (typeof num.length == 'undefined') {
      throw num.length + '/' + shift;
    }

    var _num = function() {
      var offset = 0;
      while (offset < num.length && num[offset] == 0) {
        offset += 1;
      }
      var _num = new Array(num.length - offset + shift);
      for (var i = 0; i < num.length - offset; i += 1) {
        _num[i] = num[i + offset];
      }
      return _num;
    }();

    var _this = {};

    _this.getAt = function(index) {
      return _num[index];
    };

    _this.getLength = function() {
      return _num.length;
    };

    _this.multiply = function(e) {

      var num = new Array(_this.getLength() + e.getLength() - 1);

      for (var i = 0; i < _this.getLength(); i += 1) {
        for (var j = 0; j < e.getLength(); j += 1) {
          num[i + j] ^= QRMath.gexp(QRMath.glog(_this.getAt(i) ) + QRMath.glog(e.getAt(j) ) );
        }
      }

      return qrPolynomial(num, 0);
    };

    _this.mod = function(e) {

      if (_this.getLength() - e.getLength() < 0) {
        return _this;
      }

      var ratio = QRMath.glog(_this.getAt(0) ) - QRMath.glog(e.getAt(0) );

      var num = new Array(_this.getLength() );
      for (var i = 0; i < _this.getLength(); i += 1) {
        num[i] = _this.getAt(i);
      }

      for (var i = 0; i < e.getLength(); i += 1) {
        num[i] ^= QRMath.gexp(QRMath.glog(e.getAt(i) ) + ratio);
      }

      // recursive call
      return qrPolynomial(num, 0).mod(e);
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // QRRSBlock
  //---------------------------------------------------------------------

  var QRRSBlock = function() {

    var RS_BLOCK_TABLE = [

      // L
      // M
      // Q
      // H

      // 1
      [1, 26, 19],
      [1, 26, 16],
      [1, 26, 13],
      [1, 26, 9],

      // 2
      [1, 44, 34],
      [1, 44, 28],
      [1, 44, 22],
      [1, 44, 16],

      // 3
      [1, 70, 55],
      [1, 70, 44],
      [2, 35, 17],
      [2, 35, 13],

      // 4
      [1, 100, 80],
      [2, 50, 32],
      [2, 50, 24],
      [4, 25, 9],

      // 5
      [1, 134, 108],
      [2, 67, 43],
      [2, 33, 15, 2, 34, 16],
      [2, 33, 11, 2, 34, 12],

      // 6
      [2, 86, 68],
      [4, 43, 27],
      [4, 43, 19],
      [4, 43, 15],

      // 7
      [2, 98, 78],
      [4, 49, 31],
      [2, 32, 14, 4, 33, 15],
      [4, 39, 13, 1, 40, 14],

      // 8
      [2, 121, 97],
      [2, 60, 38, 2, 61, 39],
      [4, 40, 18, 2, 41, 19],
      [4, 40, 14, 2, 41, 15],

      // 9
      [2, 146, 116],
      [3, 58, 36, 2, 59, 37],
      [4, 36, 16, 4, 37, 17],
      [4, 36, 12, 4, 37, 13],

      // 10
      [2, 86, 68, 2, 87, 69],
      [4, 69, 43, 1, 70, 44],
      [6, 43, 19, 2, 44, 20],
      [6, 43, 15, 2, 44, 16],

      // 11
      [4, 101, 81],
      [1, 80, 50, 4, 81, 51],
      [4, 50, 22, 4, 51, 23],
      [3, 36, 12, 8, 37, 13],

      // 12
      [2, 116, 92, 2, 117, 93],
      [6, 58, 36, 2, 59, 37],
      [4, 46, 20, 6, 47, 21],
      [7, 42, 14, 4, 43, 15],

      // 13
      [4, 133, 107],
      [8, 59, 37, 1, 60, 38],
      [8, 44, 20, 4, 45, 21],
      [12, 33, 11, 4, 34, 12],

      // 14
      [3, 145, 115, 1, 146, 116],
      [4, 64, 40, 5, 65, 41],
      [11, 36, 16, 5, 37, 17],
      [11, 36, 12, 5, 37, 13],

      // 15
      [5, 109, 87, 1, 110, 88],
      [5, 65, 41, 5, 66, 42],
      [5, 54, 24, 7, 55, 25],
      [11, 36, 12, 7, 37, 13],

      // 16
      [5, 122, 98, 1, 123, 99],
      [7, 73, 45, 3, 74, 46],
      [15, 43, 19, 2, 44, 20],
      [3, 45, 15, 13, 46, 16],

      // 17
      [1, 135, 107, 5, 136, 108],
      [10, 74, 46, 1, 75, 47],
      [1, 50, 22, 15, 51, 23],
      [2, 42, 14, 17, 43, 15],

      // 18
      [5, 150, 120, 1, 151, 121],
      [9, 69, 43, 4, 70, 44],
      [17, 50, 22, 1, 51, 23],
      [2, 42, 14, 19, 43, 15],

      // 19
      [3, 141, 113, 4, 142, 114],
      [3, 70, 44, 11, 71, 45],
      [17, 47, 21, 4, 48, 22],
      [9, 39, 13, 16, 40, 14],

      // 20
      [3, 135, 107, 5, 136, 108],
      [3, 67, 41, 13, 68, 42],
      [15, 54, 24, 5, 55, 25],
      [15, 43, 15, 10, 44, 16],

      // 21
      [4, 144, 116, 4, 145, 117],
      [17, 68, 42],
      [17, 50, 22, 6, 51, 23],
      [19, 46, 16, 6, 47, 17],

      // 22
      [2, 139, 111, 7, 140, 112],
      [17, 74, 46],
      [7, 54, 24, 16, 55, 25],
      [34, 37, 13],

      // 23
      [4, 151, 121, 5, 152, 122],
      [4, 75, 47, 14, 76, 48],
      [11, 54, 24, 14, 55, 25],
      [16, 45, 15, 14, 46, 16],

      // 24
      [6, 147, 117, 4, 148, 118],
      [6, 73, 45, 14, 74, 46],
      [11, 54, 24, 16, 55, 25],
      [30, 46, 16, 2, 47, 17],

      // 25
      [8, 132, 106, 4, 133, 107],
      [8, 75, 47, 13, 76, 48],
      [7, 54, 24, 22, 55, 25],
      [22, 45, 15, 13, 46, 16],

      // 26
      [10, 142, 114, 2, 143, 115],
      [19, 74, 46, 4, 75, 47],
      [28, 50, 22, 6, 51, 23],
      [33, 46, 16, 4, 47, 17],

      // 27
      [8, 152, 122, 4, 153, 123],
      [22, 73, 45, 3, 74, 46],
      [8, 53, 23, 26, 54, 24],
      [12, 45, 15, 28, 46, 16],

      // 28
      [3, 147, 117, 10, 148, 118],
      [3, 73, 45, 23, 74, 46],
      [4, 54, 24, 31, 55, 25],
      [11, 45, 15, 31, 46, 16],

      // 29
      [7, 146, 116, 7, 147, 117],
      [21, 73, 45, 7, 74, 46],
      [1, 53, 23, 37, 54, 24],
      [19, 45, 15, 26, 46, 16],

      // 30
      [5, 145, 115, 10, 146, 116],
      [19, 75, 47, 10, 76, 48],
      [15, 54, 24, 25, 55, 25],
      [23, 45, 15, 25, 46, 16],

      // 31
      [13, 145, 115, 3, 146, 116],
      [2, 74, 46, 29, 75, 47],
      [42, 54, 24, 1, 55, 25],
      [23, 45, 15, 28, 46, 16],

      // 32
      [17, 145, 115],
      [10, 74, 46, 23, 75, 47],
      [10, 54, 24, 35, 55, 25],
      [19, 45, 15, 35, 46, 16],

      // 33
      [17, 145, 115, 1, 146, 116],
      [14, 74, 46, 21, 75, 47],
      [29, 54, 24, 19, 55, 25],
      [11, 45, 15, 46, 46, 16],

      // 34
      [13, 145, 115, 6, 146, 116],
      [14, 74, 46, 23, 75, 47],
      [44, 54, 24, 7, 55, 25],
      [59, 46, 16, 1, 47, 17],

      // 35
      [12, 151, 121, 7, 152, 122],
      [12, 75, 47, 26, 76, 48],
      [39, 54, 24, 14, 55, 25],
      [22, 45, 15, 41, 46, 16],

      // 36
      [6, 151, 121, 14, 152, 122],
      [6, 75, 47, 34, 76, 48],
      [46, 54, 24, 10, 55, 25],
      [2, 45, 15, 64, 46, 16],

      // 37
      [17, 152, 122, 4, 153, 123],
      [29, 74, 46, 14, 75, 47],
      [49, 54, 24, 10, 55, 25],
      [24, 45, 15, 46, 46, 16],

      // 38
      [4, 152, 122, 18, 153, 123],
      [13, 74, 46, 32, 75, 47],
      [48, 54, 24, 14, 55, 25],
      [42, 45, 15, 32, 46, 16],

      // 39
      [20, 147, 117, 4, 148, 118],
      [40, 75, 47, 7, 76, 48],
      [43, 54, 24, 22, 55, 25],
      [10, 45, 15, 67, 46, 16],

      // 40
      [19, 148, 118, 6, 149, 119],
      [18, 75, 47, 31, 76, 48],
      [34, 54, 24, 34, 55, 25],
      [20, 45, 15, 61, 46, 16]
    ];

    var qrRSBlock = function(totalCount, dataCount) {
      var _this = {};
      _this.totalCount = totalCount;
      _this.dataCount = dataCount;
      return _this;
    };

    var _this = {};

    var getRsBlockTable = function(typeNumber, errorCorrectionLevel) {

      switch(errorCorrectionLevel) {
      case QRErrorCorrectionLevel.L :
        return RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 0];
      case QRErrorCorrectionLevel.M :
        return RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 1];
      case QRErrorCorrectionLevel.Q :
        return RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 2];
      case QRErrorCorrectionLevel.H :
        return RS_BLOCK_TABLE[(typeNumber - 1) * 4 + 3];
      default :
        return undefined;
      }
    };

    _this.getRSBlocks = function(typeNumber, errorCorrectionLevel) {

      var rsBlock = getRsBlockTable(typeNumber, errorCorrectionLevel);

      if (typeof rsBlock == 'undefined') {
        throw 'bad rs block @ typeNumber:' + typeNumber +
            '/errorCorrectionLevel:' + errorCorrectionLevel;
      }

      var length = rsBlock.length / 3;

      var list = [];

      for (var i = 0; i < length; i += 1) {

        var count = rsBlock[i * 3 + 0];
        var totalCount = rsBlock[i * 3 + 1];
        var dataCount = rsBlock[i * 3 + 2];

        for (var j = 0; j < count; j += 1) {
          list.push(qrRSBlock(totalCount, dataCount) );
        }
      }

      return list;
    };

    return _this;
  }();

  //---------------------------------------------------------------------
  // qrBitBuffer
  //---------------------------------------------------------------------

  var qrBitBuffer = function() {

    var _buffer = [];
    var _length = 0;

    var _this = {};

    _this.getBuffer = function() {
      return _buffer;
    };

    _this.getAt = function(index) {
      var bufIndex = Math.floor(index / 8);
      return ( (_buffer[bufIndex] >>> (7 - index % 8) ) & 1) == 1;
    };

    _this.put = function(num, length) {
      for (var i = 0; i < length; i += 1) {
        _this.putBit( ( (num >>> (length - i - 1) ) & 1) == 1);
      }
    };

    _this.getLengthInBits = function() {
      return _length;
    };

    _this.putBit = function(bit) {

      var bufIndex = Math.floor(_length / 8);
      if (_buffer.length <= bufIndex) {
        _buffer.push(0);
      }

      if (bit) {
        _buffer[bufIndex] |= (0x80 >>> (_length % 8) );
      }

      _length += 1;
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // qrNumber
  //---------------------------------------------------------------------

  var qrNumber = function(data) {

    var _mode = QRMode.MODE_NUMBER;
    var _data = data;

    var _this = {};

    _this.getMode = function() {
      return _mode;
    };

    _this.getLength = function(buffer) {
      return _data.length;
    };

    _this.write = function(buffer) {

      var data = _data;

      var i = 0;

      while (i + 2 < data.length) {
        buffer.put(strToNum(data.substring(i, i + 3) ), 10);
        i += 3;
      }

      if (i < data.length) {
        if (data.length - i == 1) {
          buffer.put(strToNum(data.substring(i, i + 1) ), 4);
        } else if (data.length - i == 2) {
          buffer.put(strToNum(data.substring(i, i + 2) ), 7);
        }
      }
    };

    var strToNum = function(s) {
      var num = 0;
      for (var i = 0; i < s.length; i += 1) {
        num = num * 10 + chatToNum(s.charAt(i) );
      }
      return num;
    };

    var chatToNum = function(c) {
      if ('0' <= c && c <= '9') {
        return c.charCodeAt(0) - '0'.charCodeAt(0);
      }
      throw 'illegal char :' + c;
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // qrAlphaNum
  //---------------------------------------------------------------------

  var qrAlphaNum = function(data) {

    var _mode = QRMode.MODE_ALPHA_NUM;
    var _data = data;

    var _this = {};

    _this.getMode = function() {
      return _mode;
    };

    _this.getLength = function(buffer) {
      return _data.length;
    };

    _this.write = function(buffer) {

      var s = _data;

      var i = 0;

      while (i + 1 < s.length) {
        buffer.put(
          getCode(s.charAt(i) ) * 45 +
          getCode(s.charAt(i + 1) ), 11);
        i += 2;
      }

      if (i < s.length) {
        buffer.put(getCode(s.charAt(i) ), 6);
      }
    };

    var getCode = function(c) {

      if ('0' <= c && c <= '9') {
        return c.charCodeAt(0) - '0'.charCodeAt(0);
      } else if ('A' <= c && c <= 'Z') {
        return c.charCodeAt(0) - 'A'.charCodeAt(0) + 10;
      } else {
        switch (c) {
        case ' ' : return 36;
        case '$' : return 37;
        case '%' : return 38;
        case '*' : return 39;
        case '+' : return 40;
        case '-' : return 41;
        case '.' : return 42;
        case '/' : return 43;
        case ':' : return 44;
        default :
          throw 'illegal char :' + c;
        }
      }
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // qr8BitByte
  //---------------------------------------------------------------------

  var qr8BitByte = function(data) {

    var _mode = QRMode.MODE_8BIT_BYTE;
    var _data = data;
    var _bytes = qrcode.stringToBytes(data);

    var _this = {};

    _this.getMode = function() {
      return _mode;
    };

    _this.getLength = function(buffer) {
      return _bytes.length;
    };

    _this.write = function(buffer) {
      for (var i = 0; i < _bytes.length; i += 1) {
        buffer.put(_bytes[i], 8);
      }
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // qrKanji
  //---------------------------------------------------------------------

  var qrKanji = function(data) {

    var _mode = QRMode.MODE_KANJI;
    var _data = data;

    var stringToBytes = qrcode.stringToBytesFuncs['SJIS'];
    if (!stringToBytes) {
      throw 'sjis not supported.';
    }
    !function(c, code) {
      // self test for sjis support.
      var test = stringToBytes(c);
      if (test.length != 2 || ( (test[0] << 8) | test[1]) != code) {
        throw 'sjis not supported.';
      }
    }('\u53cb', 0x9746);

    var _bytes = stringToBytes(data);

    var _this = {};

    _this.getMode = function() {
      return _mode;
    };

    _this.getLength = function(buffer) {
      return ~~(_bytes.length / 2);
    };

    _this.write = function(buffer) {

      var data = _bytes;

      var i = 0;

      while (i + 1 < data.length) {

        var c = ( (0xff & data[i]) << 8) | (0xff & data[i + 1]);

        if (0x8140 <= c && c <= 0x9FFC) {
          c -= 0x8140;
        } else if (0xE040 <= c && c <= 0xEBBF) {
          c -= 0xC140;
        } else {
          throw 'illegal char at ' + (i + 1) + '/' + c;
        }

        c = ( (c >>> 8) & 0xff) * 0xC0 + (c & 0xff);

        buffer.put(c, 13);

        i += 2;
      }

      if (i < data.length) {
        throw 'illegal char at ' + (i + 1);
      }
    };

    return _this;
  };

  //=====================================================================
  // GIF Support etc.
  //

  //---------------------------------------------------------------------
  // byteArrayOutputStream
  //---------------------------------------------------------------------

  var byteArrayOutputStream = function() {

    var _bytes = [];

    var _this = {};

    _this.writeByte = function(b) {
      _bytes.push(b & 0xff);
    };

    _this.writeShort = function(i) {
      _this.writeByte(i);
      _this.writeByte(i >>> 8);
    };

    _this.writeBytes = function(b, off, len) {
      off = off || 0;
      len = len || b.length;
      for (var i = 0; i < len; i += 1) {
        _this.writeByte(b[i + off]);
      }
    };

    _this.writeString = function(s) {
      for (var i = 0; i < s.length; i += 1) {
        _this.writeByte(s.charCodeAt(i) );
      }
    };

    _this.toByteArray = function() {
      return _bytes;
    };

    _this.toString = function() {
      var s = '';
      s += '[';
      for (var i = 0; i < _bytes.length; i += 1) {
        if (i > 0) {
          s += ',';
        }
        s += _bytes[i];
      }
      s += ']';
      return s;
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // base64EncodeOutputStream
  //---------------------------------------------------------------------

  var base64EncodeOutputStream = function() {

    var _buffer = 0;
    var _buflen = 0;
    var _length = 0;
    var _base64 = '';

    var _this = {};

    var writeEncoded = function(b) {
      _base64 += String.fromCharCode(encode(b & 0x3f) );
    };

    var encode = function(n) {
      if (n < 0) {
        // error.
      } else if (n < 26) {
        return 0x41 + n;
      } else if (n < 52) {
        return 0x61 + (n - 26);
      } else if (n < 62) {
        return 0x30 + (n - 52);
      } else if (n == 62) {
        return 0x2b;
      } else if (n == 63) {
        return 0x2f;
      }
      throw 'n:' + n;
    };

    _this.writeByte = function(n) {

      _buffer = (_buffer << 8) | (n & 0xff);
      _buflen += 8;
      _length += 1;

      while (_buflen >= 6) {
        writeEncoded(_buffer >>> (_buflen - 6) );
        _buflen -= 6;
      }
    };

    _this.flush = function() {

      if (_buflen > 0) {
        writeEncoded(_buffer << (6 - _buflen) );
        _buffer = 0;
        _buflen = 0;
      }

      if (_length % 3 != 0) {
        // padding
        var padlen = 3 - _length % 3;
        for (var i = 0; i < padlen; i += 1) {
          _base64 += '=';
        }
      }
    };

    _this.toString = function() {
      return _base64;
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // base64DecodeInputStream
  //---------------------------------------------------------------------

  var base64DecodeInputStream = function(str) {

    var _str = str;
    var _pos = 0;
    var _buffer = 0;
    var _buflen = 0;

    var _this = {};

    _this.read = function() {

      while (_buflen < 8) {

        if (_pos >= _str.length) {
          if (_buflen == 0) {
            return -1;
          }
          throw 'unexpected end of file./' + _buflen;
        }

        var c = _str.charAt(_pos);
        _pos += 1;

        if (c == '=') {
          _buflen = 0;
          return -1;
        } else if (c.match(/^\s$/) ) {
          // ignore if whitespace.
          continue;
        }

        _buffer = (_buffer << 6) | decode(c.charCodeAt(0) );
        _buflen += 6;
      }

      var n = (_buffer >>> (_buflen - 8) ) & 0xff;
      _buflen -= 8;
      return n;
    };

    var decode = function(c) {
      if (0x41 <= c && c <= 0x5a) {
        return c - 0x41;
      } else if (0x61 <= c && c <= 0x7a) {
        return c - 0x61 + 26;
      } else if (0x30 <= c && c <= 0x39) {
        return c - 0x30 + 52;
      } else if (c == 0x2b) {
        return 62;
      } else if (c == 0x2f) {
        return 63;
      } else {
        throw 'c:' + c;
      }
    };

    return _this;
  };

  //---------------------------------------------------------------------
  // gifImage (B/W)
  //---------------------------------------------------------------------

  var gifImage = function(width, height) {

    var _width = width;
    var _height = height;
    var _data = new Array(width * height);

    var _this = {};

    _this.setPixel = function(x, y, pixel) {
      _data[y * _width + x] = pixel;
    };

    _this.write = function(out) {

      //---------------------------------
      // GIF Signature

      out.writeString('GIF87a');

      //---------------------------------
      // Screen Descriptor

      out.writeShort(_width);
      out.writeShort(_height);

      out.writeByte(0x80); // 2bit
      out.writeByte(0);
      out.writeByte(0);

      //---------------------------------
      // Global Color Map

      // black
      out.writeByte(0x00);
      out.writeByte(0x00);
      out.writeByte(0x00);

      // white
      out.writeByte(0xff);
      out.writeByte(0xff);
      out.writeByte(0xff);

      //---------------------------------
      // Image Descriptor

      out.writeString(',');
      out.writeShort(0);
      out.writeShort(0);
      out.writeShort(_width);
      out.writeShort(_height);
      out.writeByte(0);

      //---------------------------------
      // Local Color Map

      //---------------------------------
      // Raster Data

      var lzwMinCodeSize = 2;
      var raster = getLZWRaster(lzwMinCodeSize);

      out.writeByte(lzwMinCodeSize);

      var offset = 0;

      while (raster.length - offset > 255) {
        out.writeByte(255);
        out.writeBytes(raster, offset, 255);
        offset += 255;
      }

      out.writeByte(raster.length - offset);
      out.writeBytes(raster, offset, raster.length - offset);
      out.writeByte(0x00);

      //---------------------------------
      // GIF Terminator
      out.writeString(';');
    };

    var bitOutputStream = function(out) {

      var _out = out;
      var _bitLength = 0;
      var _bitBuffer = 0;

      var _this = {};

      _this.write = function(data, length) {

        if ( (data >>> length) != 0) {
          throw 'length over';
        }

        while (_bitLength + length >= 8) {
          _out.writeByte(0xff & ( (data << _bitLength) | _bitBuffer) );
          length -= (8 - _bitLength);
          data >>>= (8 - _bitLength);
          _bitBuffer = 0;
          _bitLength = 0;
        }

        _bitBuffer = (data << _bitLength) | _bitBuffer;
        _bitLength = _bitLength + length;
      };

      _this.flush = function() {
        if (_bitLength > 0) {
          _out.writeByte(_bitBuffer);
        }
      };

      return _this;
    };

    var getLZWRaster = function(lzwMinCodeSize) {

      var clearCode = 1 << lzwMinCodeSize;
      var endCode = (1 << lzwMinCodeSize) + 1;
      var bitLength = lzwMinCodeSize + 1;

      // Setup LZWTable
      var table = lzwTable();

      for (var i = 0; i < clearCode; i += 1) {
        table.add(String.fromCharCode(i) );
      }
      table.add(String.fromCharCode(clearCode) );
      table.add(String.fromCharCode(endCode) );

      var byteOut = byteArrayOutputStream();
      var bitOut = bitOutputStream(byteOut);

      // clear code
      bitOut.write(clearCode, bitLength);

      var dataIndex = 0;

      var s = String.fromCharCode(_data[dataIndex]);
      dataIndex += 1;

      while (dataIndex < _data.length) {

        var c = String.fromCharCode(_data[dataIndex]);
        dataIndex += 1;

        if (table.contains(s + c) ) {

          s = s + c;

        } else {

          bitOut.write(table.indexOf(s), bitLength);

          if (table.size() < 0xfff) {

            if (table.size() == (1 << bitLength) ) {
              bitLength += 1;
            }

            table.add(s + c);
          }

          s = c;
        }
      }

      bitOut.write(table.indexOf(s), bitLength);

      // end code
      bitOut.write(endCode, bitLength);

      bitOut.flush();

      return byteOut.toByteArray();
    };

    var lzwTable = function() {

      var _map = {};
      var _size = 0;

      var _this = {};

      _this.add = function(key) {
        if (_this.contains(key) ) {
          throw 'dup key:' + key;
        }
        _map[key] = _size;
        _size += 1;
      };

      _this.size = function() {
        return _size;
      };

      _this.indexOf = function(key) {
        return _map[key];
      };

      _this.contains = function(key) {
        return typeof _map[key] != 'undefined';
      };

      return _this;
    };

    return _this;
  };

  var createDataURL = function(width, height, getPixel) {
    var gif = gifImage(width, height);
    for (var y = 0; y < height; y += 1) {
      for (var x = 0; x < width; x += 1) {
        gif.setPixel(x, y, getPixel(x, y) );
      }
    }

    var b = byteArrayOutputStream();
    gif.write(b);

    var base64 = base64EncodeOutputStream();
    var bytes = b.toByteArray();
    for (var i = 0; i < bytes.length; i += 1) {
      base64.writeByte(bytes[i]);
    }
    base64.flush();

    return 'data:image/gif;base64,' + base64;
  };

  //---------------------------------------------------------------------
  // returns qrcode function.

  return qrcode;
}();

// multibyte support
!function() {

  qrcode.stringToBytesFuncs['UTF-8'] = function(s) {
    // http://stackoverflow.com/questions/18729405/how-to-convert-utf8-string-to-byte-array
    function toUTF8Array(str) {
      var utf8 = [];
      for (var i=0; i < str.length; i++) {
        var charcode = str.charCodeAt(i);
        if (charcode < 0x80) utf8.push(charcode);
        else if (charcode < 0x800) {
          utf8.push(0xc0 | (charcode >> 6),
              0x80 | (charcode & 0x3f));
        }
        else if (charcode < 0xd800 || charcode >= 0xe000) {
          utf8.push(0xe0 | (charcode >> 12),
              0x80 | ((charcode>>6) & 0x3f),
              0x80 | (charcode & 0x3f));
        }
        // surrogate pair
        else {
          i++;
          // UTF-16 encodes 0x10000-0x10FFFF by
          // subtracting 0x10000 and splitting the
          // 20 bits of 0x0-0xFFFFF into two halves
          charcode = 0x10000 + (((charcode & 0x3ff)<<10)
            | (str.charCodeAt(i) & 0x3ff));
          utf8.push(0xf0 | (charcode >>18),
              0x80 | ((charcode>>12) & 0x3f),
              0x80 | ((charcode>>6) & 0x3f),
              0x80 | (charcode & 0x3f));
        }
      }
      return utf8;
    }
    return toUTF8Array(s);
  };

}();
  /* ---- end of qrcode-generator ---- */

  var SCRIPT_URL = (document.currentScript && document.currentScript.src) || '';
  // Guest page (PopcornMatch/Guest): someone without a Jellyfin account. They have no Jellyfin
  // token at all; the only thing they can reach is the guest API, and only after the host lets them in.
  var GUEST = document.documentElement.getAttribute('data-pm-guest') === '1';
  var GUEST_ALLOWED = { tourVote: 1, closeLayer: 1, details: 1, endSession: 1, forceNope: 1, like: 1, menu: 1, near: 1, nearLike: 1, nope: 1, openMatch: 1, openNear: 1, rethink: 1, sad: 1, sendSuper: 1, super: 1, toList: 1, toSwipe: 1, undo: 1, guestJoin: 1, guestLeave: 1 };
  var REDUCE = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
  var MAX_LIKES_SHOWN = 99;

  /* ---------------------------------------------------------------- texts */
  var TEXT = {
    it: {
      open: 'Popcorn Match: cosa guardiamo?', close: 'Chiudi', back: 'Indietro',
      newSession: 'Nuova serata', together: 'Insieme', alone: 'Da solo', withWho: 'Con chi',
      what: 'Cosa guardiamo', movies: 'Film', series: 'Serie TV', genres: 'Generi', all: 'Tutti',
      maxRuntime: 'Durata massima', any: 'Tutte', unwatched: 'Solo titoli che nessuno di voi ha visto', unwatchedSolo: 'Solo titoli che non hai visto', unwatchedHelp: 'Vale per chi entra con il proprio profilo Jellyfin.',
      pastBtn: 'Serate passate', pastTitle: 'Serate passate', pastHelp: 'I match delle serate a cui hai partecipato. Tocca un titolo per aprirlo in Jellyfin.', pastEmpty: 'Non c’è ancora nessuna serata: qui trovi i match quando ne chiudi una.', pastSeen: 'già visto', pastForget: 'Togli dall’elenco', pastForgotten: 'Serata tolta dal tuo elenco',
      create: 'Crea la serata e mostra il QR', startSolo: 'Inizia da solo', haveCode: 'Ti hanno dato un codice?', join: 'Entra',
      codePlaceholder: 'CODICE', resume: 'Riprendi la serata {code}', openTitle: 'Serate in corso', openHelp: 'Tocca «Entra» per unirti: niente QR, niente codice.', openOf: 'Serata di {host}', openEnter: 'Entra', openBack: 'Rientra',
      soloHow: 'Metti ♥ ai titoli che ti ispirano. Quando vuoi premi «Fatto»: vedi la tua lista e scegli tu, oppure lascio decidere a me.',
      sessionCode: 'Codice della serata', shareHelp: 'Gli altri aprono Popcorn Match nell\u2019app Jellyfin e inseriscono il codice, oppure aprono il link.',
      share: 'Condividi il link', copied: 'Link copiato', inGroup: 'Nel gruppo · {n}', host: 'Host', you: 'tu',
      startSwiping: 'Inizia a scorrere', waiting: 'Puoi iniziare anche subito: gli altri ti raggiungono.',
      groupTitle: 'Serata film', soloTitle: 'Solo per me', done: 'Fatto',
      progress: '{i} di {n}', undoLeft: 'puoi annullare {n}', addToList: '♥ aggiunge alla tua lista',
      hint: 'Tocca la card per i dettagli', hintSuper: 'Tocca la card per i dettagli · ★ = super ♥',
      details: 'Trama, cast e dettagli', like: 'Mi piace', nope: 'Passo', undo: 'Annulla l\u2019ultimo swipe',
      superLike: 'Super mi piace', save: 'Salva in «{list}» per dopo', unsave: 'Togli da «{list}»',
      saved: 'Salvato in «{list}»', unsaved: 'Tolto da «{list}»', likeStamp: 'MI PIACE', nopeStamp: 'PASSO',
      matchPill: '♥ Match', listPill: '♥ Nella tua lista', savedPill: 'Salvato', superPill: '★ Super ♥ di {name}',
      plot: 'Trama', director: 'Regia', runtime: 'Durata', audio: 'Audio', subtitles: 'Sottotitoli', cast: 'Cast',
      minutes: '{h}h {m}m', minutesOnly: '{m} min',
      superTitle: 'Super ♥ a {title}', superText: 'Gli altri vedranno la card evidenziata. Aggiungi una provocazione per convincerli?',
      lookingMatches: '{name} sta guardando i match ({n})', tourBtn: 'Sfida a coppie', tourTitle: 'Sfida a coppie', tourFinal: 'FINALE', tourSemi: 'SEMIFINALE', tourQuarter: 'QUARTI DI FINALE', tourRound: 'TURNO DA {n}', tourHelp: 'Tocca il film che preferisci. Quando hanno votato tutti, il vincitore passa avanti.', tourWaiting: 'Mancano: {names}', tourVoted: 'Voto dato! Mancano: {names}', tourNext: 'Decidi questa sfida', tourStarted: '{name} ha avviato la sfida a coppie', tourWon: 'Passa {title} ({a}–{b})', tourTie: 'Pareggio: passa {title} per sorteggio', tourChampion: 'HA VINTO IL TORNEO', tourNeed2: 'Servono almeno 2 match per la sfida.', tourCut: 'In gara {n} dei {of} match: quelli con più super \u2665, a parità per sorteggio.', tourToWheel: 'Più di 16 match: decide la ruota della fortuna!', wheelMany: '{n} film sulla ruota', allDoneTitle: 'Avete finito tutti!', allDoneText: '{name} ha votato l\u2019ultima carta. Match di questo giro: {n}.', allDoneNone: 'Nessun match in questo giro: guardate i possibili match o pescate altri titoli.', wheelBtn: 'Ruota della fortuna', wheelTitle: 'Ruota della fortuna', wheelHelp: 'Ognuno dà la sua spinta: tieni premuto e lascia quando la barra è al punto giusto. Quando tutti hanno spinto, la ruota gira.', wheelHold: 'Tieni premuto per spingere', wheelRelease: 'Lascia!', wheelPushed: 'Spinta data! Aspettiamo: {names}', wheelWaiting: 'Mancano: {names}', wheelSpinNow: 'Gira adesso', wheelStarted: '{name} ha avviato la ruota della fortuna', wheelDecided: 'LA RUOTA HA DECISO', wheelSpinning: 'Gira, gira…', wheelNeed2: 'Servono almeno 2 match per la ruota.', boardBtn: 'Schermo grande', boardTitle: 'Serata di {host}', boardJoin: 'Inquadra per entrare', boardPeople: 'Chi gioca', boardMatches: 'Match', boardNoMatches: 'Ancora nessun match… swipe!', boardVotes: '{n} di {of}', boardAllDone: 'Avete finito tutti! Scegliete dai match o pescate altri titoli.', boardGone: 'La serata è finita.', manyMatches: '{n} nuovi match!', manyMatchesText: 'Mentre eri via sono scattati più match. Toccane uno per aprirlo.', seeAllMatches: 'Vedi tutti i match', keepSwiping2: 'Continua', superBack: 'Nuovo mazzo: il super \u2665 è di nuovo disponibile', swiping: 'sta scorrendo · {n} voti', notStarted: 'non ha ancora iniziato', startedSwiping: '{name} ha iniziato a scorrere', openClose: 'Chiudi', openCloseAll: 'Chiudi tutte le mie serate ({n})', openClosed: 'Serata chiusa', openClosedN: '{n} serate chiuse', openSolo: 'La tua serata da solo', iosSyncTitle: 'SyncPlay non funziona nell\u2019app iOS', iosSyncText: 'L\u2019app Jellyfin per iPhone non segue i gruppi SyncPlay. Apri Jellyfin in Safari e da lì premi «Guardate insieme».', iosSyncOpen: 'Apri in Safari', iosSyncCopy: 'Copia l\u2019indirizzo', syncAuto: 'Si entra da soli tra {n} s', syncInviteTitle2: '{name} ha avviato SyncPlay',
      syncBtn: 'Guardate insieme con SyncPlay', syncHostTitle: 'SyncPlay: {title}', syncHostText: 'Ho invitato gli altri. Quando sono dentro, premi «Avvia per tutti» e il film parte insieme su ogni dispositivo.', syncIn: 'Nel gruppo', syncStartAll: 'Avvia per tutti', syncCancel: 'Annulla SyncPlay', syncInviteTitle: '{name} vi aspetta su SyncPlay', syncInviteText: 'Per guardare «{title}» tutti insieme, in sincrono.', syncJoin: 'Guarda insieme', syncLater: 'Non ora', syncJoined: 'Sei nel gruppo SyncPlay: il film parte quando lo avvia {name}.', syncNoPerm: 'Il tuo profilo Jellyfin non può usare SyncPlay: chiedi a un amministratore.', syncErr: 'SyncPlay non ha risposto. Riprova.', syncGone: 'Quel gruppo SyncPlay non esiste più.',
      collSave: 'Salva in una raccolta', collTitle: 'Salva i match in una raccolta', collHelp: 'I {n} titoli finiscono in una raccolta di Jellyfin, visibile in tutte le app.', collNew: 'Nuova raccolta', collName: 'Nome della raccolta', collExisting: 'Oppure aggiungili a una che hai già', collOk: 'Salva', collDone: '{n} titoli aggiunti a «{name}»', collNone: 'Erano già tutti in «{name}»', collNoPerm: 'Il tuo profilo Jellyfin non può gestire le raccolte: chiedi a un amministratore.', collErr: 'Non sono riuscito a salvare la raccolta.', collDefault: 'Popcorn Match · {date}',
      provoMore: 'Altre frasi', provoRandom: 'Sorprendimi', sendNoMessage: 'Invia senza messaggio', cancel: 'Annulla', superSent: 'Super ♥ inviato', superSentMsg: 'Super ♥ e provocazione inviati',
      noSuperLeft: 'Hai già usato il tuo super ♥ per stasera',
      stopTitle: 'Fermo lì.', stopText: '{name} ha usato il suo super ♥ proprio su {title}.',
      convinced: 'Ok, mi hai convinto ♥', passAnyway: 'Passo lo stesso', theyWillKnow: '{name} lo saprà. Coraggio.',
      itsMatch: 'È UN MATCH', likedByAll: 'Piace a tutti!', likedByBoth: 'Piace a entrambi!',
      tonight: 'IL FILM DI STASERA', pickedForYou: 'Scelto per te',
      playOn: 'Riproduci su un dispositivo', watchHere: 'Guarda qui', keepSwiping: 'Continua a scorrere', backToList: 'Torna alla lista',
      devicesTitle: 'Dove lo guardiamo?', noDevices: 'Nessun altro dispositivo pronto. Apri Jellyfin sulla TV con il tuo utente e riprova.',
      playing: 'In riproduzione su {device}', retry: 'Riprova',
      heartbreakKicker: 'SUPER ♥ RESPINTO', heartbreakTitle: '{name} ha passato {title}',
      sendSad: 'Manda una faccina affranta', survive: 'Sopravviverò', sadSent: 'Faccina affranta inviata. Drammatico, ma efficace.',
      superFrom: '{name} ha usato il super ♥ su {title}', joined: '{name} è entrato nella serata', titlesIn: '{name} è entrato: restano i titoli che potete vedere tutti', titlesSeen: '{name} è entrato: tolti i titoli che ha già visto', titlesOut: '{name} è uscito: tornano anche gli altri titoli', left: '{name} è uscito dalla serata',
      yourList: 'La tua lista di stasera', yourMatches: 'I vostri match',
      listIntro: 'Ecco i titoli a cui hai messo ♥. Sceglierai tu, oppure lascia decidere a me.',
      listEmpty: 'Ancora niente qui.', matchesIntro: 'I titoli che piacciono a tutti. Toccane uno per avviarlo.',
      pickForMe: 'Scegli tu per me', backToSwipe: 'Torna agli swipe', endSession: 'Chiudi la serata',
      deckDone: 'Mazzo finito', deckDoneSolo: 'Hai visto tutto il mazzo.', deckDoneGroup: 'Hai votato tutto. Guarda i match o aspetta gli altri.',
      seeList: 'Vedi la lista', seeMatches: 'Vedi i match', newDeck: 'Nuova serata',
      errEmpty: 'Nessun titolo con questi filtri. Prova ad allargarli.', errNoSession: 'Serata non trovata o già chiusa.',
      errSolo: 'Questa è una serata da solo di un\u2019altra persona.', errGeneric: 'Qualcosa è andato storto. Riprova.',
      loading: 'Un attimo…',
      startNew: 'Crea una nuova serata', startNewHelp: 'Il codice e il QR da far inquadrare agli altri compaiono appena crei la serata.', orJoin: 'Oppure entra in una serata già creata', joinHelp: 'Inserisci il codice che vedi sullo schermo di chi l\u2019ha creata.',
      scanHelp: 'Nell\u2019app Jellyfin: apri Popcorn Match e tocca «Inquadra il QR», oppure scrivi il codice. La fotocamera normale del telefono apre Jellyfin nel browser.', qrAlt: 'QR per entrare nella serata {code}',
      moreCards: 'Pesca altri titoli', noMatchEnd: 'Nessun match questa volta. Pescate altri titoli con gli stessi filtri e continuate la serata.', soloEndMore: 'Non ti ha convinto niente? Pesca altri titoli.',
      moreAdded: '{name} ha aggiunto {n} nuovi titoli', moreAddedMe: 'Aggiunti {n} nuovi titoli', errNoMore: 'Avete già visto tutti i titoli con questi filtri. Crea una nuova serata con filtri più larghi.',
      endForAll: 'Termina la serata', endForAllHelp: 'La chiude per tutti e torni alla scelta tra Insieme e Da solo.', leaveSession: 'Esci dalla serata', leaveHelp: 'Torni alla scelta tra Insieme e Da solo. Per gli altri la serata continua.',
      endConfirmTitle: 'Terminare la serata?', endConfirmText: 'La serata {code} verrà chiusa per tutti. Voti e match non si potranno recuperare.', endConfirmOk: 'Sì, termina', endSoloText: 'Voti e lista di questa serata non si potranno recuperare.', sessionClosed: 'La serata è stata chiusa',
      nearTitle: 'Possibili match', seeNear: 'Vedi i possibili match', nearIntro: 'Titoli piaciuti ad almeno una persona ma non ancora a tutti. Toccane uno per guardarlo lo stesso.', nearEmpty: 'Nessuno ha messo ♥ a niente. Pescate altri titoli!', nearMine: 'I tuoi possibili match', nearMineHelp: 'Ti sono piaciuti: manca il ♥ di qualcun altro.', nearMineEmpty: 'Per ora nessuno dei tuoi ♥ è rimasto in sospeso.', nearOthers: 'Piaciuti agli altri', nearOthersHelp: 'A loro sono piaciuti, a te no. Se cambi idea, metti il tuo ♥: potrebbe scattare il match.', nearOthersEmpty: 'Gli altri non hanno ♥ in sospeso.', missing: 'manca: {names}', meToo: '♥ Anche a me', meTooDone: 'Aggiunto il tuo ♥.', sadKicker: 'FACCINA AFFRANTA', sadTitle: '{name} ci è rimasto male per {title}', sadText: 'Aveva messo un super ♥ e tu hai passato. Ci ripensi?', rethink: '♥ Va bene, ci ripenso', standFirm: 'Resto della mia idea', sadFailed: 'Non sono riuscito a mandare la faccina. Riprova.', likedBy: '♥ {names}', ofPeople: '{n} su {of}', superBy: '★ super di {names}',
      scanQr: 'Inquadra il QR', scanTitle: 'Inquadra il QR', scanText: 'Punta la fotocamera sul QR che vedi sullo schermo di chi ha creato la serata.', usePhoto: 'Scatta o scegli una foto', scanNotFound: 'Non trovo un QR nella foto. Riprova un po\u2019 più vicino.', scanNoCamera: 'Non riesco ad aprire la fotocamera qui: scatta una foto del QR.', scanWrong: 'Questo QR non è di una serata Popcorn Match.', guestsTitle: 'Ospiti senza account', guestsHelp: 'Chi non ha un account Jellyfin può entrare da questo QR con la fotocamera del telefono. Dovrai far entrare ogni ospite tu, e potrà solo fare swipe in questa serata.', guestsOpen: 'Invita ospiti', guestsRenew: 'Mostra un nuovo QR ospiti', guestsClose: 'Chiudi l\u2019ingresso ospiti', guestsUntil: 'QR ospiti valido fino alle {time}', guestsLost: 'L\u2019ingresso ospiti è aperto fino alle {time}. Per vedere di nuovo il QR creane uno nuovo: quello vecchio smetterà di funzionare.', guestBadge: 'ospite', guestRemove: 'Rimuovi', guestAskTitle: '{name} vuole entrare', guestAskText: 'È un ospite senza account Jellyfin: potrà solo fare swipe in questa serata, nient\u2019altro.', guestLetIn: 'Fai entrare', guestNo: 'Non ora', guestWaitingList: 'In attesa di entrare', guestErr: 'Operazione non riuscita.', guestWelcome: 'Sei invitato a una serata Popcorn Match', guestIntro: 'Scegli un nome: chi ha creato la serata ti farà entrare. Non serve un account.', guestAsk: 'Chiedi di entrare', guestWaitTitle: 'In attesa di {host}', guestWaitText: 'Quando {host} ti fa entrare, si parte. Tieni aperta questa pagina.', guestRefused: 'Non sei stato fatto entrare in questa serata.', guestRemoved: 'Sei stato rimosso dalla serata.', guestEnded: 'La serata è finita. Grazie per aver giocato!', guestBadLink: 'Questo invito non è valido o è scaduto. Chiedi a chi ha creato la serata di mostrarti un nuovo QR.', guestLeft: 'Sei uscito dalla serata.', guestTooMany: 'Troppi tentativi. Riprova tra qualche minuto.', guestNoPlay: 'Il film lo farà partire chi ha creato la serata.', guestNameNeeded: 'Scrivi un nome per entrare.', guestLeaveHelp: 'Per rientrare dovrai inquadrare di nuovo il QR.', guestNamePh: 'Es. Giulia', scanHowTitle: 'Scatta una foto al QR', scanHowText: 'Jellyfin è aperto con un indirizzo http, e su http il telefono non permette a una pagina di usare la fotocamera dal vivo. Si aprirà la fotocamera: inquadra il QR, scatta e conferma la foto. Il codice lo leggo io.', scanHowTip: 'Per inquadrare in automatico serve Jellyfin su https.', takePhoto: 'Apri la fotocamera', scanFound: 'QR trovato, entro…',
      yourName: 'Il tuo nome nella serata', namePlaceholder: 'Facoltativo, es. Giulia', nameHelp: 'Utile se più persone usano lo stesso profilo Jellyfin: così ognuno ha il suo nome e i suoi voti.',
      menu: 'Opzioni della serata', restartDeck: 'Ricomincia il mazzo', restartDeckHelp: 'Cancella i tuoi voti e riparti dal primo titolo. I match già trovati restano.', restartDeckHelpSolo: 'Cancella i tuoi voti e svuota la lista, poi riparti dal primo titolo.',
      newSessionHelp: 'Esci da questa serata e scegli nuovi filtri.', showCode: 'Codice e partecipanti', restarted: 'Si riparte dal primo titolo'
    },
    en: {
      open: 'Popcorn Match: what are we watching?', close: 'Close', back: 'Back',
      newSession: 'New session', together: 'Together', alone: 'Solo', withWho: 'Who with',
      what: 'What to watch', movies: 'Movies', series: 'TV shows', genres: 'Genres', all: 'All',
      maxRuntime: 'Maximum length', any: 'Any', unwatched: 'Only titles none of you has watched', unwatchedSolo: 'Only titles you haven\u2019t watched', unwatchedHelp: 'It counts for those who join with their own Jellyfin profile.',
      pastBtn: 'Past evenings', pastTitle: 'Past evenings', pastHelp: 'The matches of the evenings you took part in. Tap a title to open it in Jellyfin.', pastEmpty: 'No evenings yet: you find the matches here once you close one.', pastSeen: 'already watched', pastForget: 'Remove from the list', pastForgotten: 'Evening removed from your list',
      create: 'Start and show the QR', startSolo: 'Start solo', haveCode: 'Were you given a code?', join: 'Join',
      codePlaceholder: 'CODE', openTitle: 'Sessions in progress', openHelp: 'Tap \u201cJoin\u201d to hop in: no QR, no code.', openOf: '{host}\u2019s session', openEnter: 'Join', openBack: 'Rejoin', resume: 'Resume session {code}',
      soloHow: 'Give ♥ to whatever tempts you. Tap \u201cDone\u201d whenever you like: see your list and choose, or let me pick.',
      sessionCode: 'Session code', shareHelp: 'The others open Popcorn Match in the Jellyfin app and enter the code, or open the link.',
      share: 'Share the link', copied: 'Link copied', inGroup: 'In the group · {n}', host: 'Host', you: 'you',
      startSwiping: 'Start swiping', waiting: 'You can start right away: the others will catch up.',
      groupTitle: 'Movie night', soloTitle: 'Just for me', done: 'Done',
      progress: '{i} of {n}', undoLeft: '{n} undo left', addToList: '♥ adds to your list',
      hint: 'Tap the card for details', hintSuper: 'Tap the card for details · ★ = super ♥',
      details: 'Plot, cast and details', like: 'Like', nope: 'Pass', undo: 'Undo the last swipe',
      superLike: 'Super like', save: 'Save to \u201c{list}\u201d for later', unsave: 'Remove from \u201c{list}\u201d',
      saved: 'Saved to \u201c{list}\u201d', unsaved: 'Removed from \u201c{list}\u201d', likeStamp: 'LIKE', nopeStamp: 'PASS',
      matchPill: '♥ Match', listPill: '♥ On your list', savedPill: 'Saved', superPill: '★ Super ♥ from {name}',
      plot: 'Plot', director: 'Director', runtime: 'Runtime', audio: 'Audio', subtitles: 'Subtitles', cast: 'Cast',
      minutes: '{h}h {m}m', minutesOnly: '{m} min',
      superTitle: 'Super ♥ for {title}', superText: 'The others will see this card highlighted. Add a little provocation to win them over?',
      lookingMatches: '{name} is looking at the matches ({n})', tourBtn: 'Head-to-head', tourTitle: 'Head-to-head', tourFinal: 'FINAL', tourSemi: 'SEMI-FINAL', tourQuarter: 'QUARTER-FINALS', tourRound: 'ROUND OF {n}', tourHelp: 'Tap the film you prefer. Once everyone has voted, the winner goes through.', tourWaiting: 'Still to vote: {names}', tourVoted: 'Voted! Still to vote: {names}', tourNext: 'Decide this duel', tourStarted: '{name} started a head-to-head', tourWon: '{title} goes through ({a}\u2013{b})', tourTie: 'Tie: {title} goes through by draw', tourChampion: 'TOURNAMENT WINNER', tourNeed2: 'A head-to-head needs at least 2 matches.', tourCut: '{n} of the {of} matches are in: the ones with the most super \u2665, ties by draw.', tourToWheel: 'More than 16 matches: the wheel of fortune decides!', wheelMany: '{n} films on the wheel', allDoneTitle: 'Everyone\u2019s done!', allDoneText: '{name} voted the last card. Matches this round: {n}.', allDoneNone: 'No matches this round: look at the possible matches or draw more titles.', wheelBtn: 'Wheel of fortune', wheelTitle: 'Wheel of fortune', wheelHelp: 'Everyone gives it a push: hold and let go when the bar is just right. Once everyone has pushed, the wheel spins.', wheelHold: 'Hold to push', wheelRelease: 'Let go!', wheelPushed: 'Pushed! Waiting for: {names}', wheelWaiting: 'Still to push: {names}', wheelSpinNow: 'Spin now', wheelStarted: '{name} started the wheel of fortune', wheelDecided: 'THE WHEEL HAS SPOKEN', wheelSpinning: 'Round and round…', wheelNeed2: 'The wheel needs at least 2 matches.', boardBtn: 'Big screen', boardTitle: '{host}\u2019s session', boardJoin: 'Scan to join', boardPeople: 'Playing', boardMatches: 'Matches', boardNoMatches: 'No matches yet… swipe!', boardVotes: '{n} of {of}', boardAllDone: 'Everyone\u2019s done! Pick from the matches or draw more titles.', boardGone: 'The session is over.', manyMatches: '{n} new matches!', manyMatchesText: 'Several matches came in at once. Tap one to open it.', seeAllMatches: 'See all matches', keepSwiping2: 'Continue', superBack: 'New deck: your super \u2665 is back', swiping: 'swiping · {n} votes', notStarted: 'hasn\u2019t started yet', startedSwiping: '{name} started swiping', openClose: 'Close', openCloseAll: 'Close all my sessions ({n})', openClosed: 'Session closed', openClosedN: '{n} sessions closed', openSolo: 'Your solo session', iosSyncTitle: 'SyncPlay doesn\u2019t work in the iOS app', iosSyncText: 'The Jellyfin app for iPhone doesn\u2019t follow SyncPlay groups. Open Jellyfin in Safari and tap \u201cWatch together\u201d there.', iosSyncOpen: 'Open in Safari', iosSyncCopy: 'Copy the address', syncAuto: 'Joining by itself in {n} s', syncInviteTitle2: '{name} started SyncPlay',
      syncBtn: 'Watch together with SyncPlay', syncHostTitle: 'SyncPlay: {title}', syncHostText: 'The others have been invited. Once they\u2019re in, tap \u201cStart for everyone\u201d and the film starts together on every device.', syncIn: 'In the group', syncStartAll: 'Start for everyone', syncCancel: 'Cancel SyncPlay', syncInviteTitle: '{name} is waiting on SyncPlay', syncInviteText: 'To watch \u201c{title}\u201d all together, in sync.', syncJoin: 'Watch together', syncLater: 'Not now', syncJoined: 'You\u2019re in the SyncPlay group: the film starts when {name} starts it.', syncNoPerm: 'Your Jellyfin profile can\u2019t use SyncPlay: ask an administrator.', syncErr: 'SyncPlay didn\u2019t answer. Try again.', syncGone: 'That SyncPlay group no longer exists.',
      collSave: 'Save to a collection', collTitle: 'Save the matches to a collection', collHelp: 'The {n} titles go into a Jellyfin collection, visible in every app.', collNew: 'New collection', collName: 'Collection name', collExisting: 'Or add them to one you already have', collOk: 'Save', collDone: '{n} titles added to \u201c{name}\u201d', collNone: 'They were all already in \u201c{name}\u201d', collNoPerm: 'Your Jellyfin profile can\u2019t manage collections: ask an administrator.', collErr: 'Couldn\u2019t save the collection.', collDefault: 'Popcorn Match · {date}',
      provoMore: 'More lines', provoRandom: 'Surprise me', sendNoMessage: 'Send without a message', cancel: 'Cancel', superSent: 'Super ♥ sent', superSentMsg: 'Super ♥ and provocation sent',
      noSuperLeft: 'You already used your super ♥ tonight',
      stopTitle: 'Hold it.', stopText: '{name} spent their super ♥ on {title}.',
      convinced: 'Fine, you win ♥', passAnyway: 'Pass anyway', theyWillKnow: '{name} will know. Be brave.',
      itsMatch: 'IT\u2019S A MATCH', likedByAll: 'Everyone likes it!', likedByBoth: 'You both like it!',
      tonight: 'TONIGHT\u2019S PICK', pickedForYou: 'Picked for you',
      playOn: 'Play on a device', watchHere: 'Watch here', keepSwiping: 'Keep swiping', backToList: 'Back to the list',
      devicesTitle: 'Where shall we watch?', noDevices: 'No other device is ready. Open Jellyfin on the TV with your user and try again.',
      playing: 'Playing on {device}', retry: 'Try again',
      heartbreakKicker: 'SUPER ♥ TURNED DOWN', heartbreakTitle: '{name} passed on {title}',
      sendSad: 'Send a heartbroken face', survive: 'I\u2019ll survive', sadSent: 'Heartbroken face sent. Dramatic, but effective.',
      superFrom: '{name} super-liked {title}', joined: '{name} joined the session', titlesIn: '{name} joined: now only titles you can all watch', titlesSeen: '{name} joined: the titles they\u2019ve already watched are out', titlesOut: '{name} left: the other titles are back', left: '{name} left the session',
      yourList: 'Your list for tonight', yourMatches: 'Your matches',
      listIntro: 'These are the titles you gave ♥ to. Choose one, or let me decide.',
      listEmpty: 'Nothing here yet.', matchesIntro: 'Titles everyone likes. Tap one to start it.',
      pickForMe: 'Pick one for me', backToSwipe: 'Back to swiping', endSession: 'End the session',
      deckDone: 'Deck finished', deckDoneSolo: 'You went through the whole deck.', deckDoneGroup: 'You voted on everything. Check the matches or wait for the others.',
      seeList: 'See the list', seeMatches: 'See the matches', newDeck: 'New session',
      errEmpty: 'No titles match these filters. Try widening them.', errNoSession: 'Session not found, or already closed.',
      errSolo: 'This is someone else\u2019s solo session.', errGeneric: 'Something went wrong. Please try again.',
      loading: 'One moment…',
      startNew: 'Start a new session', startNewHelp: 'The code and the QR for the others appear as soon as you start the session.', orJoin: 'Or join a session someone already started', joinHelp: 'Enter the code shown on the screen of whoever created it.',
      scanHelp: 'In the Jellyfin app: open Popcorn Match and tap \u201cScan the QR\u201d, or type the code. The phone\u2019s own camera opens Jellyfin in the browser.', qrAlt: 'QR to join session {code}',
      moreCards: 'Draw more titles', noMatchEnd: 'No match this time. Draw more titles with the same filters and keep the session going.', soloEndMore: 'Nothing grabbed you? Draw more titles.',
      moreAdded: '{name} added {n} new titles', moreAddedMe: '{n} new titles added', errNoMore: 'You have seen every title with these filters. Start a new session with wider filters.',
      endForAll: 'End the session', endForAllHelp: 'Closes it for everyone and takes you back to choosing Together or Solo.', leaveSession: 'Leave the session', leaveHelp: 'Takes you back to choosing Together or Solo. The others keep going.',
      endConfirmTitle: 'End the session?', endConfirmText: 'Session {code} will close for everyone. Votes and matches can\u2019t be recovered.', endConfirmOk: 'Yes, end it', endSoloText: 'Votes and the list of this session can\u2019t be recovered.', sessionClosed: 'The session was closed',
      nearTitle: 'Possible matches', seeNear: 'See possible matches', nearIntro: 'Titles liked by at least one person but not by everyone yet. Tap one to watch it anyway.', nearEmpty: 'Nobody gave ♥ to anything. Draw more titles!', nearMine: 'Your possible matches', nearMineHelp: 'You liked these: someone else\u2019s ♥ is missing.', nearMineEmpty: 'None of your ♥ is waiting on anyone right now.', nearOthers: 'Liked by the others', nearOthersHelp: 'They liked these, you didn\u2019t. Changed your mind? Add your ♥: it might be a match.', nearOthersEmpty: 'The others have no ♥ waiting.', missing: 'missing: {names}', meToo: '♥ Me too', meTooDone: 'Your ♥ is in.', sadKicker: 'HEARTBROKEN FACE', sadTitle: '{name} is gutted about {title}', sadText: 'They gave it a super ♥ and you passed. Second thoughts?', rethink: '♥ Fine, I\u2019ll reconsider', standFirm: 'I\u2019m sticking to it', sadFailed: 'Couldn\u2019t send the face. Try again.', likedBy: '♥ {names}', ofPeople: '{n} of {of}', superBy: '★ super from {names}',
      scanQr: 'Scan the QR', scanTitle: 'Scan the QR', scanText: 'Point the camera at the QR on the screen of whoever created the session.', usePhoto: 'Take or pick a photo', scanNotFound: 'No QR found in that photo. Try again a little closer.', scanNoCamera: 'The camera can\u2019t open here: take a photo of the QR instead.', scanWrong: 'This QR isn\u2019t a Popcorn Match session.', guestsTitle: 'Guests without an account', guestsHelp: 'People without a Jellyfin account can join from this QR with their phone camera. You let each guest in yourself, and they can only swipe in this session.', guestsOpen: 'Invite guests', guestsRenew: 'Show a new guest QR', guestsClose: 'Close guest entry', guestsUntil: 'Guest QR valid until {time}', guestsLost: 'Guest entry is open until {time}. To see the QR again, make a new one: the old one will stop working.', guestBadge: 'guest', guestRemove: 'Remove', guestAskTitle: '{name} wants to join', guestAskText: 'A guest without a Jellyfin account: they can only swipe in this session, nothing else.', guestLetIn: 'Let them in', guestNo: 'Not now', guestWaitingList: 'Waiting to join', guestErr: 'That didn\u2019t work.', guestWelcome: 'You\u2019re invited to a Popcorn Match session', guestIntro: 'Pick a name: whoever created the session will let you in. No account needed.', guestAsk: 'Ask to join', guestWaitTitle: 'Waiting for {host}', guestWaitText: 'As soon as {host} lets you in, you\u2019re off. Keep this page open.', guestRefused: 'You weren\u2019t let into this session.', guestRemoved: 'You were removed from the session.', guestEnded: 'The session is over. Thanks for playing!', guestBadLink: 'This invite isn\u2019t valid or has expired. Ask whoever created the session to show you a new QR.', guestLeft: 'You left the session.', guestTooMany: 'Too many attempts. Try again in a few minutes.', guestNoPlay: 'Whoever created the session will start the film.', guestNameNeeded: 'Type a name to join.', guestLeaveHelp: 'To come back you\u2019ll need to scan the QR again.', guestNamePh: 'E.g. Julia', scanHowTitle: 'Take a photo of the QR', scanHowText: 'Jellyfin is open over plain http, and on http the phone doesn\u2019t let a page use the live camera. The camera will open: point it at the QR, take the shot and confirm it. I\u2019ll read the code.', scanHowTip: 'Scanning without a photo needs Jellyfin over https.', takePhoto: 'Open the camera', scanFound: 'QR found, joining…',
      yourName: 'Your name in the session', namePlaceholder: 'Optional, e.g. Julia', nameHelp: 'Handy when several people use the same Jellyfin profile: everyone gets their own name and votes.',
      menu: 'Session options', restartDeck: 'Restart the deck', restartDeckHelp: 'Clears your votes and starts again from the first title. Matches already found are kept.', restartDeckHelpSolo: 'Clears your votes and empties your list, then starts again from the first title.',
      newSessionHelp: 'Leave this session and pick new filters.', showCode: 'Code and people', restarted: 'Starting again from the first title'
    }
  };

  var PROVOCATIONS = {
    it: ["Se dici no, stasera i popcorn li fai tu.", "Dammi fiducia: guarda almeno il trailer.", "Ti ricordo chi ha scelto l\u2019ultimo film bello.", "Passalo pure, ma la prossima serata scelgo io.", "Ho messo il super \u2665. Sai cosa significa. Non farmelo ripetere.", "Se passi questo, il telecomando resta a me per una settimana.", "Un s\u00ec e ti lascio l\u2019ultima manciata di popcorn.", "Ho visto il tuo dito esitare. Fidati del dito.", "Questo \u00e8 il film. Gli altri sono solo comparse.", "Dimmi di s\u00ec e non commento quando ti addormenti a met\u00e0.", "Rifiutarlo \u00e8 legale. Ma moralmente discutibile.", "Pensa a quanto sarai felice tra due ore.", "Ho gi\u00e0 scaldato il divano. Non deludere il divano.", "Se dici no, la coperta stasera \u00e8 tutta mia.", "Ti offro la parte morbida del divano. Affare fatto?", "\u00c8 il film che non sapevi di voler vedere.", "Mi gioco la reputazione su questo. Coraggio.", "Se non ti piace, scegli tu i prossimi tre. Promesso.", "Swipe a destra e ti preparo la cioccolata calda.", "Ogni volta che passi un super \u2665, un pop-corn piange.", "Lo so che lo vuoi. Lo sa anche il tuo pollice.", "Ultima occasione prima che io faccia gli occhioni dolci.", "Fidati: \u00e8 meglio dell\u2019ennesimo episodio che riguardi.", "D\u00ec di s\u00ec e domani i piatti li lavo io.", "Il mio intuito non sbaglia mai. Quasi mai. Oggi no.", "Questo film ha il mio timbro di garanzia.", "Se passi, stasera niente spoiler\u2026 forse.", "Ho un buon presentimento. Tu hai un buon pollice.", "Non \u00e8 un consiglio, \u00e8 una profezia.", "Pensaci bene: chi ti ha consigliato quella serie che ami?", "S\u00ec, \u00e8 lungo. S\u00ec, ne vale la pena.", "Dammi questo e non ti chiedo pi\u00f9 niente. Fino a domani.", "Se rifiuti, lo guardo da solo e poi te lo racconto tutto.", "Il super \u2665 non si d\u00e0 a chiunque. Onoralo.", "Ti preparo gli snack migliori. Quelli nascosti.", "Dai, che stasera siamo in vena di capolavori.", "Lo dicono le stelle. E anche la critica.", "Swipe a destra: il destino ringrazia.", "Se \u00e8 no, almeno dimmelo guardandomi negli occhi.", "Ho sacrificato il mio unico super \u2665 per questo. Capisci?"],
    en: ["Say no and you\u2019re on popcorn duty tonight.", "Trust me: at least watch the trailer.", "Remember who picked the last good movie.", "Pass if you must, but I pick next time.", "I used my super \u2665. You know what that means.", "Pass this and the remote is mine for a week.", "Say yes and the last handful of popcorn is yours.", "I saw your thumb hesitate. Trust the thumb.", "This is the film. The rest are just extras.", "Say yes and I won\u2019t mention it when you fall asleep halfway.", "Turning it down is legal. Morally questionable, though.", "Think how happy you\u2019ll be in two hours.", "I\u2019ve already warmed up the couch. Don\u2019t let the couch down.", "Say no and the blanket is all mine tonight.", "You get the comfy end of the couch. Deal?", "It\u2019s the film you didn\u2019t know you wanted.", "I\u2019m staking my reputation on this one. Go on.", "If you hate it, you pick the next three. Promise.", "Swipe right and I\u2019ll make hot chocolate.", "Every time you pass a super \u2665, a popcorn kernel cries.", "I know you want it. So does your thumb.", "Last chance before the puppy eyes come out.", "Trust me: better than rewatching that episode again.", "Say yes and I\u2019ll do the dishes tomorrow.", "My gut is never wrong. Almost never. Not today.", "This film comes with my personal guarantee.", "Pass it and tonight there may be spoilers.", "I have a good feeling. You have a good thumb.", "It\u2019s not a suggestion, it\u2019s a prophecy.", "Who told you about that show you love? Exactly.", "Yes, it\u2019s long. Yes, it\u2019s worth it.", "Give me this one and I\u2019ll ask for nothing else. Until tomorrow.", "Say no and I\u2019ll watch it alone and tell you everything.", "A super \u2665 isn\u2019t given lightly. Honour it.", "I\u2019ll bring out the good snacks. The hidden ones.", "Come on, tonight we\u2019re in the mood for a masterpiece.", "The stars say yes. So do the critics.", "Swipe right: destiny will thank you.", "If it\u2019s a no, at least look me in the eye.", "I spent my only super \u2665 on this. Do you understand?"]
  };
  var HEARTBREAK = {
    it: ["Il cuore ha fatto crack. Per\u00f2 il divano ti vuole ancora bene.", "Ha letto la tua provocazione. E ha passato lo stesso. Brutale.", "Un super \u2665 lanciato nel vuoto. Il vuoto non ha risposto.", "Hai giocato la tua carta migliore. L\u2019altro aveva il jolly.", "Respinto. Il film ti manda un abbraccio.", "Nessun match, solo popcorn e malinconia.", "Il tuo super \u2665 \u00e8 tornato indietro con un biglietto: \u00abno grazie\u00bb.", "Ferita profonda. Rimedio consigliato: cioccolato.", "Quel film sarebbe stato perfetto. Lo sappiamo solo noi due.", "Hai perso questa battaglia. La guerra dei film continua.", "Rifiutato con eleganza. Ma sempre rifiutato.", "Il cuore \u00e8 spezzato, il gusto resta impeccabile.", "Un giorno capiranno. Non stasera.", "Niente da fare: era un no grande come un cinema.", "Il super \u2665 \u00e8 finito nel cestino dei popcorn bruciati.", "Hai lottato con onore. Il divano \u00e8 fiero di te.", "Prendi un fazzoletto. E il prossimo swipe.", "Hanno detto no al tuo capolavoro. Rispettiamo il lutto.", "Tranquillo: almeno tu hai buon gusto.", "Il film ti saluta dalla lista dei \u00abforse un\u2019altra volta\u00bb."],
    en: ["Your heart just went crack. The couch still loves you, though.", "They read your provocation. And passed anyway. Brutal.", "A super \u2665 thrown into the void. The void didn\u2019t answer.", "You played your best card. They had the joker.", "Rejected. The film sends you a hug.", "No match, just popcorn and melancholy.", "Your super \u2665 came back with a note: \u201cno thanks\u201d.", "Deep wound. Recommended cure: chocolate.", "That film would have been perfect. Only we know.", "You lost this battle. The movie war goes on.", "Turned down gracefully. Still turned down.", "Heart broken, taste impeccable.", "One day they\u2019ll understand. Not tonight.", "Nothing doing: it was a no the size of a cinema.", "Your super \u2665 ended up with the burnt popcorn.", "You fought with honour. The couch is proud of you.", "Grab a tissue. And the next swipe.", "They said no to your masterpiece. Let\u2019s observe a moment of silence.", "Don\u2019t worry: at least you have good taste.", "The film waves from the \u201cmaybe another time\u201d pile."]
  };
  var AVATAR_COLORS = [['#6D5AE6', '#FFFFFF'], ['#F2A65A', '#1A1206'], ['#7FD1C1', '#0B2A25'], ['#E86A7A', '#2A0B10'], ['#9DB4D9', '#0E1A2E'], ['#F4C95D', '#2A2006']];

  /* ---------------------------------------------------------------- state */
  var S = {
    cfg: null, lang: 'en', root: null, view: 'start', layer: null, queue: [], toast: '', toastTimer: null,
    session: null, deck: [], voted: {}, typed: 0, since: 0, poll: null, busy: false, genres: [], genresFor: null,
    form: { mode: 'group', itemType: 'Movie', genres: [], maxRuntime: 150, unwatched: true, code: '', name: '' }
  };

  function t(key, vars) {
    var s = (TEXT[S.lang] && TEXT[S.lang][key]) || TEXT.en[key] || key;
    if (vars) Object.keys(vars).forEach(function (k) { s = s.split('{' + k + '}').join(vars[k]); });
    return s;
  }
  function esc(v) {
    return String(v === null || v === undefined ? '' : v).replace(/[&<>"']/g, function (c) {
      return { '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c];
    });
  }
  // Quote marks as each language writes them.
  function quote(text) { return S.lang === 'it' ? '«' + esc(text) + '»' : '\u201c' + esc(text) + '\u201d'; }
  function pick(list) { return list[Math.floor(Math.random() * list.length)]; }

  /* ---------------------------------------------------------------- server */
  function client() { return window.ApiClient || null; }
  function token() {
    var c = client();
    if (c && typeof c.accessToken === 'function' && c.accessToken()) return c.accessToken();
    try {
      var creds = JSON.parse(localStorage.getItem('jellyfin_credentials') || '{}');
      var server = (creds.Servers || [])[0];
      return server && server.AccessToken;
    } catch (e) { return null; }
  }
  function url(path) {
    var c = client();
    if (c && typeof c.getUrl === 'function') return c.getUrl('PopcornMatch/' + path);
    return SCRIPT_URL.replace(/client\.js.*$/, '') + path;
  }
  function deviceId() {
    var c = client();
    try { return c && typeof c.deviceId === 'function' ? c.deviceId() : null; } catch (e) { return null; }
  }
  // Each phone (or browser tab) is its own person in a session, even with the same Jellyfin profile.
  function store(kind) { try { return window[kind]; } catch (e) { return null; } }
  function getKey(kind, key) { var st = store(kind); try { return st ? st.getItem(key) : null; } catch (e) { return null; } }
  function setKey(kind, key, value) { var st = store(kind); try { if (st) { if (value === null) st.removeItem(key); else st.setItem(key, value); } } catch (e) { /* private mode */ } }
  function newId() {
    var a = new Uint8Array(12);
    (window.crypto || window.msCrypto).getRandomValues(a);
    return Array.prototype.map.call(a, function (b) { return ('0' + b.toString(16)).slice(-2); }).join('');
  }
  function clientId() {
    var id = getKey('sessionStorage', 'pm-client');
    if (!id) { id = newId(); setKey('sessionStorage', 'pm-client', id); }
    return id;
  }

  // Jellyfin's own API (SyncPlay), with the user's own token and permissions.
  // The Jellyfin app for iPhone/iPad (a web view with NativeShell): it doesn't follow SyncPlay groups.
  function isIosApp() {
    var ua = navigator.userAgent || '';
    var ios = /iPhone|iPad|iPod/.test(ua) || (/Macintosh/.test(ua) && navigator.maxTouchPoints > 1);
    return ios && !!window.NativeShell;
  }
  function webAddress() {
    var c = client(), base = '';
    try { base = c && typeof c.serverAddress === 'function' ? c.serverAddress() : ''; } catch (e) { base = ''; }
    return (base || location.origin).replace(/\/+$/, '') + '/web/';
  }
  function jf(path, method, body) {
    var c = client();
    if (GUEST || !c || typeof c.getUrl !== 'function') return Promise.reject(new Error('no_client'));
    var parse = function (r) {
      if (!r || typeof r.text !== 'function') return r === undefined ? null : r;
      if (r.ok === false) { var e = new Error(String(r.status)); e.status = r.status; throw e; }
      return r.text().then(function (txt) { try { return txt ? JSON.parse(txt) : null; } catch (x) { return null; } });
    };
    // Through the Jellyfin app's own connection when it offers one: same headers, same device
    // session as its live connection, so SyncPlay acts on this very app (the iOS app included).
    if (typeof c.fetch === 'function') {
      return c.fetch({
        url: c.getUrl(path),
        type: method || 'GET',
        data: body === undefined ? undefined : JSON.stringify(body),
        contentType: 'application/json'
      }, true).then(parse, function (r) {
        var e = new Error(String((r && r.status) || 'failed'));
        e.status = r && r.status;
        throw e;
      });
    }
    return fetch(c.getUrl(path), {
      method: method || 'GET',
      headers: { 'Authorization': jfAuth(c), 'Content-Type': 'application/json' },
      body: body === undefined ? undefined : JSON.stringify(body)
    }).then(parse);
  }
  // Same identity as the Jellyfin app on this device, so SyncPlay acts on this very device.
  function jfAuth(c) {
    function v(name) { try { return typeof c[name] === 'function' ? c[name]() : null; } catch (e) { return null; } }
    var parts = [], q = function (x) { return String(x).replace(/"/g, ''); };
    if (v('appName')) parts.push('Client="' + q(v('appName')) + '"');
    if (v('deviceName')) parts.push('Device="' + q(v('deviceName')) + '"');
    if (v('deviceId')) parts.push('DeviceId="' + q(v('deviceId')) + '"');
    if (v('appVersion')) parts.push('Version="' + q(v('appVersion')) + '"');
    parts.push('Token="' + q(token()) + '"');
    return 'MediaBrowser ' + parts.join(', ');
  }
  function syncErr(e) { showToast(e && (e.status === 401 || e.status === 403) ? t('syncNoPerm') : t('syncErr')); }
  function syncWatch(groupId) {
    if (S.syncTimer) clearTimeout(S.syncTimer);
    S.syncTimer = null;
    if (!S.layer || S.layer.type !== 'syncHost' || S.layer.group !== groupId) return;
    jf('SyncPlay/' + groupId).then(function (g) {
      if (!S.layer || S.layer.type !== 'syncHost') return;
      S.layer.people = (g && g.Participants) || [];
      render();
      S.syncTimer = setTimeout(function () { syncWatch(groupId); }, 2000);
    }).catch(function () { S.syncTimer = setTimeout(function () { syncWatch(groupId); }, 4000); });
  }
  function guestSecret() { return getKey('sessionStorage', 'pm-guest'); }
  function guestPath(path) {
    if (path === 'Config' || path === 'Guest/Config') return 'Guest/Config';
    if (path === 'Guest/Join') return path;
    var m = /^Sessions\/[^/?]*\?since=(\d+)$/.exec(path);
    if (m) return 'Guest/State?since=' + m[1];
    if (/^Sessions\/[^/?]*\/Wheel\/Push$/.test(path)) return 'Guest/WheelPush';
    if (/^Sessions\/[^/?]*\/Tourney\/Vote$/.test(path)) return 'Guest/TourneyVote';
    m = /^Sessions\/[^/?]*\/(Deck|Vote|Undo|Near|Sad|Leave|Looking)(\?.*)?$/.exec(path);
    if (m) return 'Guest/' + m[1];
    if (path.indexOf('Guest/') === 0) return path;
    return null;
  }
  function api(path, method, body) {
    if (GUEST) {
      var gp = guestPath(path);
      if (!gp) { var no = new Error('guest_forbidden'); no.status = 403; no.code = 'guest_forbidden'; return Promise.reject(no); }
      return fetch(url(gp), {
        method: method || 'GET',
        credentials: 'omit',
        cache: 'no-store',
        headers: { 'Content-Type': 'application/json', 'X-PopcornMatch-Guest': guestSecret() || '' },
        body: body === undefined ? undefined : JSON.stringify(body)
      }).then(function (r) {
        if (!r.ok) return r.text().then(function (txt) { var e = new Error(txt || String(r.status)); e.status = r.status; e.code = (txt || '').replace(/"/g, ''); throw e; });
        if (r.status === 204) return null;
        return r.json();
      }).then(function (data) {
        // The guest state wraps the session: unwrap it, or report where the guest stands.
        if (/^Guest\/State/.test(gp) && data) {
          if (data.Status === 'in' && data.State) return data.State;
          var e = new Error(data.Status); e.status = data.Status === 'waiting' ? 202 : 410; e.code = data.Status; e.guest = data; throw e;
        }
        return data;
      });
    }
    return fetch(url(path), {
      method: method || 'GET',
      headers: { 'Authorization': 'MediaBrowser Token="' + token() + '"', 'Content-Type': 'application/json', 'X-PopcornMatch-Client': clientId() },
      body: body === undefined ? undefined : JSON.stringify(body)
    }).then(function (r) {
      if (!r.ok) return r.text().then(function (txt) { var e = new Error(txt || String(r.status)); e.status = r.status; e.code = (txt || '').replace(/"/g, ''); throw e; });
      if (r.status === 204) return null;
      return r.json();
    });
  }
  function imageUrl(id, height) {
    var c = client();
    var path = 'Items/' + id + '/Images/Primary?fillHeight=' + (height || 900) + '&quality=90';
    if (c && typeof c.getUrl === 'function') return c.getUrl(path);
    return SCRIPT_URL.replace(/PopcornMatch\/client\.js.*$/, '') + path;
  }
  function errorText(e) {
    var code = e && e.code;
    if (code === 'empty_deck') return t('errEmpty');
    if (code === 'no_session' || (e && e.status === 404)) return t('errNoSession');
    if (code === 'solo_session') return t('errSolo');
    if (code === 'no_more') return t('errNoMore');
    return t('errGeneric');
  }

  /* ---------------------------------------------------------------- language */
  function resolveLang() {
    var pref = S.cfg && S.cfg.Language;
    if (pref === 'it' || pref === 'en') return pref;
    var l = (document.documentElement.lang || navigator.language || 'en').toLowerCase();
    return l.indexOf('it') === 0 ? 'it' : 'en';
  }
  function langName(code) {
    try {
      var dn = new Intl.DisplayNames([S.lang], { type: 'language' });
      var name = dn.of(code);
      if (name && name.toLowerCase() !== code) return name.charAt(0).toUpperCase() + name.slice(1);
    } catch (e) { /* unknown code */ }
    return code.toUpperCase();
  }
  function provocations() {
    var custom = S.cfg && S.cfg.Provocations && S.cfg.Provocations[S.lang];
    return custom && custom.length ? custom : PROVOCATIONS[S.lang];
  }
  // A few phrases picked at random each time, so they never feel the same.
  function provoSample(n, avoid) {
    var all = provocations().slice(), out = [];
    var pool = all.filter(function (p) { return !avoid || avoid.indexOf(p) < 0; });
    if (pool.length < n) pool = all;
    while (out.length < n && pool.length) out.push(pool.splice(Math.floor(Math.random() * pool.length), 1)[0]);
    return out;
  }
  function heartbreakLine() {
    var custom = S.cfg && S.cfg.Heartbreak && S.cfg.Heartbreak[S.lang];
    return pick(custom && custom.length ? custom : HEARTBREAK[S.lang]);
  }
  function listName() { return S.lang === 'it' ? 'Da vedere' : 'Watch later'; }

  /* ---------------------------------------------------------------- icons */
  var I = {
    close: '<svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"/></svg>',
    back: '<svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M15 5l-7 7 7 7"/></svg>',
    heart: '<svg width="26" height="26" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M12 20.5s-7.5-4.6-7.5-10.4A4.3 4.3 0 0 1 12 7.3a4.3 4.3 0 0 1 7.5 2.8c0 5.8-7.5 10.4-7.5 10.4z"/></svg>',
    heartSm: '<svg width="14" height="14" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M12 20.5s-7.5-4.6-7.5-10.4A4.3 4.3 0 0 1 12 7.3a4.3 4.3 0 0 1 7.5 2.8c0 5.8-7.5 10.4-7.5 10.4z"/></svg>',
    x: '<svg width="26" height="26" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.4" stroke-linecap="round" aria-hidden="true"><path d="M6 6l12 12M18 6L6 18"/></svg>',
    star: '<svg width="24" height="24" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><path d="M12 2.8l2.8 5.8 6.3.9-4.6 4.4 1.1 6.3L12 17.2l-5.6 3 1.1-6.3L2.9 9.5l6.3-.9z"/></svg>',
    undo: '<svg width="21" height="21" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><path d="M9 14L4 9l5-5"/><path d="M4 9h10a6 6 0 0 1 0 12h-3"/></svg>',
    bookmark: function (on) { return '<svg width="20" height="20" viewBox="0 0 24 24" fill="' + (on ? 'currentColor' : 'none') + '" stroke="currentColor" stroke-width="2" stroke-linejoin="round" aria-hidden="true"><path d="M6 3.5h12v17l-6-4-6 4z"/></svg>'; },
    more: '<svg width="22" height="22" viewBox="0 0 24 24" fill="currentColor" aria-hidden="true"><circle cx="5" cy="12" r="2"/><circle cx="12" cy="12" r="2"/><circle cx="19" cy="12" r="2"/></svg>',
    info: '<svg width="18" height="18" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="12" cy="12" r="9"/><path d="M12 11v6M12 7.5v.5"/></svg>',
    tomato: '<svg width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><circle cx="12" cy="14" r="8" fill="#E8452C"/><path d="M12 6c-1.5-2-4-2.3-5-1.6 1.7.2 2.9 1 3.3 2.1-1.7-.3-3.3.2-4 1.2 2.2-.3 4 .2 5.1 1.1.6-1.3 2.2-2 4.3-1.9-.9-.9-2.3-1.2-3.6-.9z" fill="#3E9B3A"/></svg>',
    splat: '<svg width="16" height="16" viewBox="0 0 24 24" aria-hidden="true"><path fill="#6DBE45" d="M12 3l1.6 4 3.9-1.8-1.3 4.1 4.3.8-3.5 2.6 3 3.2-4.3-.4.4 4.3-3.4-2.7L12 21l-1.3-3.9-3.4 2.7.4-4.3-4.3.4 3-3.2-3.5-2.6 4.3-.8-1.3-4.1 3.9 1.8z"/></svg>',
    camera: '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round" aria-hidden="true"><path d="M4 8h3l2-3h6l2 3h3v11H4z"/><circle cx="12" cy="13" r="3.5"/></svg>',
    tv: '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true"><rect x="3" y="5" width="18" height="12" rx="2"/><path d="M8 21h8"/></svg>',
    group: '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="9" cy="8" r="3.5"/><path d="M2.5 20c.8-3.6 3.4-5.5 6.5-5.5s5.7 1.9 6.5 5.5"/><circle cx="17" cy="9" r="2.5"/><path d="M16.5 14.5c2.6.2 4.4 1.9 5 5"/></svg>',
    person: '<svg width="20" height="20" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" aria-hidden="true"><circle cx="12" cy="8" r="3.5"/><path d="M5.5 20c.8-3.6 3.4-5.5 6.5-5.5s5.7 1.9 6.5 5.5"/></svg>',
    cards: '<svg width="24" height="24" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linejoin="round" aria-hidden="true"><rect x="7" y="3" width="12" height="16" rx="2" transform="rotate(8 13 11)"/><rect x="4" y="5" width="12" height="16" rx="2" fill="currentColor" fill-opacity=".15"/></svg>',
    broken: '<svg width="72" height="72" viewBox="0 0 24 24" aria-hidden="true"><path fill="#E86A7A" d="M12 20.5s-7.5-4.6-7.5-10.4A4.3 4.3 0 0 1 12 7.3a4.3 4.3 0 0 1 7.5 2.8c0 5.8-7.5 10.4-7.5 10.4z"/><path d="M12 7.6l-1.6 3.2 2.4 1.8-2 3.1 1.4 2.4" fill="none" stroke="#1F1216" stroke-width="1.6" stroke-linejoin="round" stroke-linecap="round"/></svg>'
  };

  /* ---------------------------------------------------------------- helpers for cards */
  function me() { return S.session && S.session.Participants.filter(function (p) { return p.IsMe; })[0]; }
  function others() { return S.session ? S.session.Participants.filter(function (p) { return !p.IsMe; }) : []; }
  function isSolo() { return S.session && S.session.Mode === 'solo'; }
  function superEnabled() { return S.cfg && S.cfg.EnableSuperLike && !isSolo(); }
  function currentIndex() {
    for (var i = 0; i < S.deck.length; i++) if (!S.deck[i].MyVote) return i;
    return -1;
  }
  function entryById(id) { return S.deck.filter(function (d) { return d.Card.Id === id; })[0]; }
  function runtime(min) {
    if (!min) return '';
    if (min < 60) return t('minutesOnly', { m: min });
    return min % 60 ? t('minutes', { h: Math.floor(min / 60), m: min % 60 }) : Math.floor(min / 60) + 'h';
  }
  function meta(c) {
    return [c.Year, runtime(c.RuntimeMinutes), (c.Genres || []).slice(0, 2).join(', ')].filter(Boolean).join(' · ');
  }
  function avatar(p, i, size) {
    var col = AVATAR_COLORS[i % AVATAR_COLORS.length];
    var dim = size ? 'width:' + size + 'px;height:' + size + 'px;font-size:' + Math.round(size * 0.4) + 'px;' : '';
    return '<span class="sn-avatar" style="' + dim + 'background:' + col[0] + ';color:' + col[1] + '">' + esc((p.Name || '?').charAt(0).toUpperCase()) + '</span>';
  }
  function poster(id, cls, height, eager) {
    return '<img alt="" draggable="false" decoding="async"' + (eager ? '' : ' loading="lazy"') + ' src="' + esc(imageUrl(id, height)) + '"' + (cls ? ' class="' + cls + '"' : '') + '>';
  }
  var POSTER_H = 720;
  var BLUR_H = 32;
  function critic(c, big) {
    if (S.cfg && S.cfg.ShowCriticRating === false) return '';
    if (c.CriticRating === null || c.CriticRating === undefined) return '';
    var fresh = c.CriticRating >= 60;
    return '<span class="sn-critic ' + (fresh ? 'fresh' : 'rotten') + '" title="Rotten Tomatoes"' + (big ? ' style="font-size:13px"' : '') + '>' +
      (fresh ? I.tomato : I.splat) + Math.round(c.CriticRating) + '%</span>';
  }
  function filtersText() {
    var f = S.session.Filters || {};
    var parts = [isSolo() ? null : S.session.Code, f.ItemType === 'Series' ? t('series') : t('movies')];
    if (f.MaxRuntimeMinutes) parts.push('≤ ' + runtime(f.MaxRuntimeMinutes));
    return parts.filter(Boolean).join(' · ');
  }

  /* ---------------------------------------------------------------- open / close */
  function ensureStyles() {
    if (document.getElementById('sn-style')) return;
    var link = document.createElement('link');
    link.id = 'sn-style';
    link.rel = 'stylesheet';
    link.href = url('client.css');
    document.head.appendChild(link);
  }

  var touch = null;
  function scrollerFor(el) {
    while (el && el !== S.root) {
      var oy = getComputedStyle(el).overflowY;
      if ((oy === 'auto' || oy === 'scroll') && el.scrollHeight > el.clientHeight + 1) return el;
      el = el.parentElement;
    }
    return null;
  }
  function onTouchStart(e) {
    if (e.touches.length !== 1) { touch = null; return; }
    touch = { y: e.touches[0].clientY, box: scrollerFor(e.target) };
  }
  function onTouchMove(e) {
    var t = e.target;
    if (t && t.closest && t.closest('input[type=range]')) return;
    if (drag || !touch || !touch.box || e.touches.length !== 1) { if (e.cancelable) e.preventDefault(); return; }
    var box = touch.box, dy = e.touches[0].clientY - touch.y;
    var atTop = box.scrollTop <= 0, atEnd = box.scrollTop + box.clientHeight >= box.scrollHeight - 1;
    if ((dy > 0 && atTop) || (dy < 0 && atEnd)) { if (e.cancelable) e.preventDefault(); }
  }

  // Freeze Jellyfin's page while the overlay is open (iOS ignores overflow:hidden alone).
  var pageLock = null;
  function lockPage() {
    if (pageLock) return;
    var b = document.body, y = window.scrollY || 0;
    pageLock = { y: y, css: b.style.cssText };
    b.style.position = 'fixed';
    b.style.top = -y + 'px';
    b.style.left = '0';
    b.style.right = '0';
    b.style.width = '100%';
    b.style.overflow = 'hidden';
    document.documentElement.style.overflow = 'hidden';
  }
  function unlockPage() {
    if (!pageLock) return;
    document.body.style.cssText = pageLock.css;
    document.documentElement.style.overflow = '';
    window.scrollTo(0, pageLock.y);
    pageLock = null;
  }

  function ensureRoot() {
    ensureStyles();
    if (!S.root) {
      S.root = document.createElement('div');
      S.root.id = 'sn-root';
      S.root.setAttribute('role', 'dialog');
      S.root.setAttribute('aria-modal', 'true');
      S.root.addEventListener('click', onClick);
      S.root.addEventListener('pointerdown', function (e) {
        var hold = e.target.closest && e.target.closest('[data-hold="wheel"]');
        if (hold) { e.preventDefault(); wheelHoldStart(hold); }
      });
      // Broken posters just disappear (no inline handlers: the guest page forbids them).
      S.root.addEventListener('error', function (e) { if (e.target && e.target.tagName === 'IMG') e.target.remove(); }, true);
      if (GUEST) S.root.className = 'sn-guest';
      S.root.addEventListener('change', onChange);
      S.root.addEventListener('input', onInput);
      // Phones: no page movement behind or inside the overlay. Only a list that really has
      // more to show may scroll, and never past its ends (that pulled the whole page around).
      S.root.addEventListener('touchstart', onTouchStart, { passive: true });
      S.root.addEventListener('touchmove', onTouchMove, { passive: false });
      S.root.addEventListener('keydown', function (e) { if (e.key === 'Escape') { if (S.layer) closeLayer(); else close(); } });
    }
    if (!S.root.parentNode) document.body.appendChild(S.root);
    S.root.setAttribute('lang', S.lang);
  }

  function open(joinCode) {
    var go = function () {
      S.lang = resolveLang();
      ensureRoot();
      lockPage();
      var entry = document.querySelector('.sn-header-float, .sn-fab');
      if (entry) entry.style.display = 'none';
      var last = null;
      try { last = JSON.parse(getKey('localStorage', 'pm-last') || 'null'); } catch (e) { last = null; }
      var saved = last && last.code;
      if (joinCode) { joinSession(joinCode, false); return; }
      if (S.session) { S.view = S.view === 'start' ? 'swipe' : S.view; render(); startPolling(); return; }
      S.view = 'start';
      S.form.maxRuntime = S.cfg ? S.cfg.DefaultMaxRuntimeMinutes : 150;
      S.form.resume = saved;
      S.form.name = getKey('localStorage', 'pm-name') || S.form.name || '';
      render();
      loadGenres();
      loadOpen();
      loadPast();
    };
    if (S.cfg) go();
    else api('Config').then(function (c) { S.cfg = c; go(); }).catch(function () { S.cfg = { Language: 'auto', EnableSoloMode: true, EnableSuperLike: true, MaxUndo: 3, DefaultMaxRuntimeMinutes: 150 }; go(); });
  }

  function close() {
    stopScan();
    if (S.board) { boardStop(); S.view = 'start'; }
    // In a group session keep a quiet ear open: a SyncPlay invite must reach this phone even
    // with Popcorn Match closed. Nothing is shown except that invite.
    if (!(S.session && !GUEST && !isSolo())) stopPolling();
    if (S.root && S.root.parentNode) S.root.parentNode.removeChild(S.root);
    unlockPage();
    try { showEntry(); } catch (e) { /* ignore */ }
    S.layer = null;
  }

  function amHost() { var m = me(); return !!(m && m.IsHost); }

  function endSession() {
    if (GUEST) {
      api('Guest/Leave', 'POST').catch(function () {});
      guestDone('left');
      return;
    }
    if (S.session) {
      var forAll = amHost() || isSolo();
      api('Sessions/' + S.session.Code + (forAll ? '/End' : '/Leave'), 'POST').catch(function () {});
    }
    resetLocal();
  }

  function resetLocal() {
    setKey('localStorage', 'pm-last', null);
    S.session = null; S.deck = []; S.since = 0; S.queue = [];
    S.view = 'start'; S.layer = null;
    stopPolling();
    S.form.resume = null;
    render();
    loadGenres();
    loadOpen();
    loadPast();
  }

  /* ---------------------------------------------------------------- sessions */
  function loadGenres() {
    var type = S.form.itemType;
    if (S.genresFor === type) return;
    api('Genres?itemType=' + encodeURIComponent(type)).then(function (g) {
      if (S.form.itemType !== type) return;   // changed meanwhile
      S.genres = g || []; S.genresFor = type;
      S.form.genres = S.form.genres.filter(function (x) { return S.genres.indexOf(x) >= 0; });
      if (S.view === 'start') renderNews(true);
    }).catch(function () {});
  }

  function createSession() {
    if (S.busy) return;
    S.busy = true; render();
    api('Sessions', 'POST', {
      Mode: S.form.mode, ItemType: S.form.itemType, Genres: S.form.genres,
      MaxRuntimeMinutes: S.form.maxRuntime || null, UnwatchedOnly: S.form.unwatched,
      Name: S.form.mode === 'solo' ? null : (S.form.name || null)
    }).then(function (state) {
      return afterJoin(state, state.Mode === 'solo' ? 'swipe' : 'lobby');
    }).catch(function (e) { S.busy = false; showToast(errorText(e)); render(); });
  }

  function joinSession(code, resume) {
    code = String(code || '').trim().toUpperCase();
    if (!code) return;
    // Resuming after the app was closed: come back as the same person, not a new one.
    if (resume) {
      var last = null;
      try { last = JSON.parse(getKey('localStorage', 'pm-last') || 'null'); } catch (e) { last = null; }
      if (last && last.code === code && last.client) setKey('sessionStorage', 'pm-client', last.client);
    }
    S.busy = true; render();
    var q = S.form.name ? '?name=' + encodeURIComponent(S.form.name) : '';
    api('Sessions/' + encodeURIComponent(code) + '/Join' + q, 'POST').then(function (state) {
      return afterJoin(state, 'lobby');
    }).catch(function (e) {
      S.busy = false;
      // Gone for good only if the server says so: after a moment without network one can still go back in.
      if (e && e.status === 404) {
        if (resume) setKey('localStorage', 'pm-last', null);
        if (S.form.resume === code) S.form.resume = null;
      }
      S.view = 'start';
      showToast(errorText(e)); render(); loadGenres();
    });
  }

  function afterJoin(state, view) {
    setKey('localStorage', 'pm-last', JSON.stringify({ code: state.Code, client: clientId() }));
    S.form.resume = state.Code;
    return api('Sessions/' + state.Code + '/Deck?lang=' + S.lang).then(function (deck) {
      S.session = state; S.since = state.LastSeq || 0;
      S.deck = deck || []; S.voted = {};
      S.busy = false;
      S.view = currentIndex() > 0 ? 'swipe' : view;
      render();
      startPolling();
    });
  }

  /* ---------------------------------------------------------------- guests */
  function guestStart() {
    S.lang = resolveLang();
    ensureRoot();
    // The invite is read once from the link, then removed from the address bar.
    var inv = (location.hash || '').replace(/^#/, '');
    if (/^[A-Za-z0-9_-]{43}$/.test(inv)) setKey('sessionStorage', 'pm-invite', inv);
    if (location.hash) history.replaceState(null, '', location.pathname);
    var go = function () {
      S.lang = resolveLang();
      ensureRoot();
      S.form.name = getKey('localStorage', 'pm-name') || '';
      if (guestSecret()) { S.view = 'guestWait'; render(); guestCheck(); return; }
      if (getKey('sessionStorage', 'pm-invite')) { S.view = 'guestJoin'; render(); return; }
      S.guestEnd = 'bad'; S.view = 'guestDone'; render();
    };
    api('Config').then(function (c) { S.cfg = c; go(); }).catch(function () { S.cfg = { Language: 'auto', EnableSuperLike: true, MaxUndo: 3 }; go(); });
  }
  function guestJoin() {
    if (S.busy) return;
    var name = (S.form.name || '').trim();
    if (!name) { showToast(t('guestNameNeeded')); return; }
    S.busy = true; render();
    api('Guest/Join', 'POST', { Invite: getKey('sessionStorage', 'pm-invite'), Name: name }).then(function (r) {
      S.busy = false;
      setKey('sessionStorage', 'pm-guest', r.Secret);
      setKey('sessionStorage', 'pm-invite', null);
      S.guestHost = r.Host;
      S.view = 'guestWait'; render();
      guestCheck();
    }).catch(function (e) {
      S.busy = false;
      if (e && e.status === 429) { render(); showToast(t('guestTooMany')); return; }
      setKey('sessionStorage', 'pm-invite', null);
      S.guestEnd = 'bad'; S.view = 'guestDone'; render();
    });
  }
  function guestCheck() {
    if (S.guestTimer) clearTimeout(S.guestTimer);
    S.guestTimer = null;
    api('Sessions/?since=0').then(function (state) {
      S.session = state; S.since = state.LastSeq || 0;
      return api('Sessions//Deck').then(function (deck) {
        S.deck = deck || [];
        S.view = 'swipe';
        render(true);
        startPolling();
      });
    }).catch(function (e) {
      if (e && e.status === 202) {
        if (e.guest && e.guest.Host && S.guestHost !== e.guest.Host) { S.guestHost = e.guest.Host; render(); }
        S.guestTimer = setTimeout(guestCheck, 2000);
        return;
      }
      if (e && (e.status === 429 || e.status === 0 || !e.status)) { S.guestTimer = setTimeout(guestCheck, 5000); return; }
      guestDone(e && e.code);
    });
  }
  function guestDone(code) {
    stopPolling();
    if (S.guestTimer) clearTimeout(S.guestTimer);
    S.guestTimer = null;
    setKey('sessionStorage', 'pm-guest', null);
    S.session = null; S.deck = []; S.layer = null; S.queue = [];
    S.guestEnd = code === 'refused' || code === 'removed' || code === 'left' ? code : 'ended';
    S.view = 'guestDone';
    render(true);
  }

  // Sessions in progress on this server (start screen only).
  function loadOpen() {
    if (GUEST) return;
    api('Sessions').then(function (list) {
      var before = JSON.stringify(S.open || []);
      S.open = list || [];
      renderNews(JSON.stringify(S.open) !== before);
    }).catch(function () {});
  }
  function loadPast() {
    if (GUEST) return;
    api('Evenings').then(function (list) {
      var before = JSON.stringify(S.past || []);
      S.past = list || [];
      renderNews(JSON.stringify(S.past) !== before);
    }).catch(function () {});
  }
  setInterval(function () {
    if (!GUEST && S.view === 'start' && S.root && S.root.parentNode && !document.hidden && !S.session) loadOpen();
  }, 5000);

  function startPolling() {
    stopPolling();
    var every = Math.max(1, Math.min(10, (S.cfg && S.cfg.PollSeconds) || 3));
    S.poll = setInterval(pollOnce, every * 1000);
  }
  function stopPolling() { if (S.poll) clearInterval(S.poll); S.poll = null; }

  function pollOnce() {
    if (!S.session || document.hidden) return;
    // One question at a time: on a slow network several answers would bring the same news.
    if (S.asking && Date.now() - S.asking < 20000) return;
    var code = S.session.Code, since = S.since, mine = S.asking = Date.now();
    var over = function () { if (S.asking === mine) S.asking = 0; return !!S.session && S.session.Code === code; };
    api('Sessions/' + code + '?since=' + since).then(function (state) {
      // Not for a session left meanwhile, nor news already told.
      if (!over() || S.since !== since) return;
      var events = state.Events || [];
      // Someone just made their first vote: tell the room.
      var before = {};
      ((S.session && S.session.Participants) || []).forEach(function (p) { before[p.Name] = p.Voted || 0; });
      (state.Participants || []).forEach(function (p) {
        if (!p.IsMe && before[p.Name] === 0 && p.Voted > 0) showToast(t('startedSwiping', { name: p.Name }));
      });
      S.session = state;
      S.since = Math.max(S.since, state.LastSeq || 0);
      S.deck.forEach(function (d) { d.Matched = (state.Matches || []).indexOf(d.Card.Id) >= 0; });
      if (S.deckOld && !events.some(function (e) { return e.Type === 'deck' || e.Type === 'titles'; })) freshDeck();
      events.forEach(handleEvent);
      // The wheel or the head-to-head was called off (someone came in who can't see one of its titles).
      if (S.layer && ((S.layer.type === 'wheel' && !state.Wheel && !S.wheelAnimating) || (S.layer.type === 'tourney' && !state.Tourney))) {
        S.layer = null; render();
      }
      var closed = !(S.root && S.root.parentNode);
      if (closed) {
        var invite = S.layer && S.layer.type === 'syncInvite' ? S.layer : null;
        S.queue = S.queue.filter(function (q) { if (q.type === 'syncInvite' && !invite) { invite = q; return false; } return true; });
        if (!invite) return;
        // Reopen just for the invite.
        S.lang = resolveLang(); ensureRoot(); lockPage(); safe(showEntry);
        S.layer = invite; render(); syncCountdown(invite);
        return;
      }
      if (!S.layer) showQueued();
      if (S.layer && S.layer.type === 'wheel') wheelShow();
      else if (S.layer && S.layer.type === 'tourney') tourShow();
      else if (S.layer && S.layer.type === 'board') { /* not used */ }
      else if (S.layer) refreshHeader();
      else if (S.view === 'lobby' || S.view === 'list') render();
      else { refreshHeader(); refreshActions(); }
    }).catch(function (e) {
      if (!over()) return;
      if (GUEST) { if (e && (e.status === 410 || e.status === 403 || e.status === 404)) guestDone(e.code); return; }
      if (e && e.status === 404) { resetLocal(); showToast(t('sessionClosed')); }
    });
  }

  function handleEvent(ev) {
    var entry = ev.ItemId ? entryById(ev.ItemId) : null;
    if (ev.Type === 'joined') showToast(t('joined', { name: ev.From }));
    else if (ev.Type === 'deck') {
      showToast(t('moreAdded', { name: ev.From, n: ev.Message }) + ((S.cfg || {}).EnableSuperLike !== false ? ' · ' + t('superBack') : ''));
      freshDeck();
    }
    else if (ev.Type === 'left') showToast(t('left', { name: ev.From }));
    else if (ev.Type === 'titles') {
      // Someone who can't see every title came in or went away: the deck is no longer the same.
      showToast(t(ev.Message === 'out' ? 'titlesOut' : ev.Message === 'seen' ? 'titlesSeen' : 'titlesIn', { name: ev.From }));
      freshDeck();
    }
    else if (ev.Type === 'match' && entry) { entry.Matched = true; S.queue.push({ type: 'match', entry: entry }); }
    else if (ev.Type === 'super' && entry) {
      entry.SuperFrom = (entry.SuperFrom || []).concat([{ Name: ev.From, Message: ev.Message }]);
      showToast(t('superFrom', { name: ev.From, title: ev.Title }));
      if (S.view === 'swipe' && !S.layer) render();
    } else if (ev.Type === 'heartbreak') {
      S.queue.push({ type: 'heartbreak', from: ev.From, title: ev.Title, item: ev.ItemId, line: heartbreakLine() });
    } else if (ev.Type === 'guest' && amHost()) {
      S.queue.push({ type: 'guestAsk', name: ev.From, id: ev.Message });
      if (!S.layer) showQueued();
    } else if (ev.Type === 'alldone') {
      S.queue.push({ type: 'alldone', from: ev.From, n: parseInt(ev.Message || '0', 10) });
      if (!S.layer) showQueued();
    } else if (ev.Type === 'tourney') {
      showToast(t('tourStarted', { name: ev.From }));
      tourShow();
    } else if (ev.Type === 'duel' || ev.Type === 'champion') {
      tourShow();
    } else if (ev.Type === 'wheel') {
      showToast(t('wheelStarted', { name: ev.From }));
      wheelShow();
    } else if (ev.Type === 'wheelspin') {
      wheelShow();
    } else if (ev.Type === 'looking') {
      showToast(t('lookingMatches', { name: ev.From, n: ev.Message || '0' }));
    } else if (ev.Type === 'syncplay' && !GUEST && isIosApp()) {
      S.queue.push({ type: 'iosSync' });
      if (!S.layer) showQueued();
    } else if (ev.Type === 'syncplay' && !GUEST) {
      // The film is about to start: the invite jumps ahead of anything on screen (a match
      // pop-up, details...), which comes back afterwards.
      var invite = { type: 'syncInvite', from: ev.From, title: ev.Title, item: ev.ItemId, group: ev.Message };
      if (S.layer && S.layer.type !== 'syncInvite' && S.layer.type !== 'syncHost') {
        if (S.layer.type !== 'menu' && S.layer.type !== 'scan') S.queue.unshift(S.layer);
        if (S.layer.type === 'scan') stopScan();
        S.layer = null;
      }
      if (!S.layer) { S.layer = invite; render(); syncCountdown(invite); }
      else S.queue.push(invite);
    } else if (ev.Type === 'sad') {
      S.queue.push({ type: 'sad', from: ev.From, title: ev.Title, item: ev.ItemId });
      if (!S.layer) showQueued();
    }
  }
  /* ---------------------------------------------------------------- head-to-head */
  function tourRoundName(n) {
    if (n <= 2) return t('tourFinal');
    if (n <= 4) return t('tourSemi');
    if (n <= 8) return t('tourQuarter');
    return t('tourRound', { n: n });
  }
  function tourResultText(last) {
    if (!last || !last.Winner) return '';
    return last.Tie ? t('tourTie', { title: last.Winner.Title }) : t('tourWon', { title: last.Winner.Title, a: last.For, b: last.Against });
  }
  function tourDuelHtml(tr, interactive) {
    function side(c, i) {
      var chosen = tr.MyVote === i, cls = 'sn-duel-side' + (chosen ? ' on' : '') + (tr.MyVote >= 0 && !chosen ? ' off' : '');
      var inner = '<span class="sn-duel-poster">' + poster(c.Id) + '</span><strong>' + esc(c.Title) + '</strong><span class="sn-meta">' + esc(meta(c)) + '</span>';
      return interactive && tr.MyVote < 0
        ? '<button class="' + cls + '" data-a="tourVote" data-v="' + i + '">' + inner + '</button>'
        : '<div class="' + cls + '">' + inner + '</div>';
    }
    return '<div class="sn-duel">' + side(tr.Left, 0) + '<span class="sn-vs">VS</span>' + side(tr.Right, 1) + '</div>';
  }
  function tourShow() {
    var tr = S.session && S.session.Tourney;
    if (!tr) return;
    if (!(S.root && S.root.parentNode)) { S.lang = resolveLang(); ensureRoot(); lockPage(); safe(showEntry); }
    if (tr.Last && S.tourSeen !== tr.Id + ':' + tr.Last.Duel) {
      S.tourSeen = tr.Id + ':' + tr.Last.Duel;
      showToast(tourResultText(tr.Last));
    }
    if (tr.Champion) {
      if (S.tourDone === tr.Id) return;
      S.tourDone = tr.Id;
      var entry = entryById(tr.Champion.Id) || { Card: tr.Champion };
      S.layer = { type: 'match', entry: entry, tourney: true };
      render();
      api('Sessions/' + S.session.Code + '/Tourney/Close', 'POST').catch(function () {});
      return;
    }
    if (!S.layer || S.layer.type !== 'tourney') {
      if (S.layer && S.layer.type !== 'menu' && S.layer.type !== 'scan') S.queue.unshift(S.layer);
      S.layer = { type: 'tourney' };
    }
    render();
    if (!S.tourTimer) S.tourTimer = setTimeout(function () {
      S.tourTimer = null;
      if (S.layer && S.layer.type === 'tourney') pollOnce();
    }, 1000);
  }

  /* ---------------------------------------------------------------- big screen (TV) */
  // Read only: watches a group session without joining it. Polls the board every 2 s.
  function boardStart(code) {
    boardStop();
    S.board = { code: code, data: null, seenMatches: null, spun: null };
    S.view = 'board'; S.layer = null; render();
    boardPoll();
  }
  function boardStop() {
    if (S.board && S.board.timer) clearTimeout(S.board.timer);
    S.board = null;
  }
  function boardPoll() {
    var b = S.board;
    if (!b) return;
    api('Sessions/' + b.code + '/Board').then(function (d) {
      if (S.board !== b) return;
      var fresh = b.seenMatches !== null && d.Matches.length > b.seenMatches;
      b.seenMatches = d.Matches.length;
      b.data = d;
      if (fresh) { b.party = true; }
      if (!b.animating && S.view === 'board') {
        // The wheel must still be on screen when it starts to turn.
        var w = d.Wheel, spin = w && w.Winner >= 0 && b.spun !== w.Id;
        if (spin) { b.spun = w.Id; b.animating = true; }
        render();
        if (spin) {
          wheelSpinAnim(S.root, w, function () { b.animating = false; b.winner = w.Items[w.Winner]; b.party = true; render(); });
        }
      }
      var quick = (d.Wheel && d.Wheel.Winner < 0) || (d.Tourney && !d.Tourney.Champion);
      b.timer = setTimeout(boardPoll, quick ? 1000 : 2000);
    }).catch(function (e) {
      if (S.board !== b) return;
      if (e && e.status === 404) { b.gone = true; render(); return; }
      b.timer = setTimeout(boardPoll, 4000);
    });
  }
  function viewBoard() {
    var b = S.board || {}, d = b.data;
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="boardClose" aria-label="' + esc(t('close')) + '">' + I.close + '</button>' +
      '<div class="sn-top-text"><h1>Popcorn Match</h1><p>' + esc(d ? t('boardTitle', { host: d.Host }) : t('loading')) + '</p></div></div>';
    if (b.gone) return h + '<div class="sn-scroll" style="align-items:center;justify-content:center"><p class="sn-big">' + esc(t('boardGone')) + '</p></div>';
    if (!d) return h + '<div class="sn-scroll"><p class="sn-meta">' + esc(t('loading')) + '</p></div>';
    var party = !!b.party;
    b.party = false;
    h += '<div class="sn-board">' + (party ? confetti() : '');
    // left: join QR, people
    h += '<div class="sn-board-side"><div class="sn-board-qr">' + qrSvg(joinLink(d.Code), 220) + '</div>' +
      '<span class="sn-meta">' + esc(t('boardJoin')) + '</span><span class="sn-code">' + esc(d.Code) + '</span>' +
      '<span class="sn-label" style="margin-top:12px">' + esc(t('boardPeople')) + '</span>';
    d.Participants.forEach(function (p, i) {
      var pct = d.DeckSize ? Math.min(100, Math.round(p.Voted * 100 / d.DeckSize)) : 0;
      h += '<div class="sn-board-person">' + avatar(p, i) + '<span class="sn-board-name">' + esc(p.Name) +
        (p.Likes !== null && p.Likes !== undefined ? ' <span style="color:var(--sn-accent-text)">♥ ' + p.Likes + '</span>' : '') +
        '<span class="sn-board-bar"><span style="width:' + pct + '%"></span></span>' +
        '<span class="sn-meta">' + esc(t('boardVotes', { n: Math.min(p.Voted, d.DeckSize), of: d.DeckSize })) + '</span></span></div>';
    });
    h += '</div><div class="sn-board-main">';
    if (d.AllDone) h += '<div class="sn-board-banner">' + esc(t('boardAllDone')) + '</div>';
    if (d.Tourney && d.Tourney.Left && d.Tourney.Right) {
      h += '<div class="sn-board-wheel"><span class="sn-kicker">' + esc(tourRoundName(d.Tourney.InRound)) + '</span>' +
        (d.Tourney.Last ? '<p class="sn-meta" style="color:var(--sn-teal)">' + esc(tourResultText(d.Tourney.Last)) + '</p>' : '') +
        tourDuelHtml(d.Tourney, false) +
        '<p class="sn-meta">' + esc(t('tourWaiting', { names: d.Tourney.Waiting.join(', ') || '…' })) + '</p></div>';
    } else if (d.Tourney && d.Tourney.Champion) {
      if (b.champ !== d.Tourney.Id) { b.champ = d.Tourney.Id; b.party = true; }
      h += '<div class="sn-board-winner"><span class="sn-kicker">' + esc(t('tourChampion')) + '</span><div class="sn-board-poster">' + poster(d.Tourney.Champion.Id) + '</div><strong>' + esc(d.Tourney.Champion.Title) + '</strong></div>';
    } else if (d.Wheel && (d.Wheel.Winner < 0 || b.animating)) {
      h += '<div class="sn-board-wheel"><span class="sn-kicker">' + esc(t('wheelTitle').toUpperCase()) + '</span>' + wheelSvg(d.Wheel, 420) +
        (d.Wheel.Winner < 0 ? '<p class="sn-meta">' + esc(t('wheelWaiting', { names: (d.Wheel.Waiting || []).join(', ') || '…' })) + '</p>' : '') + '</div>';
    } else if (b.winner) {
      h += '<div class="sn-board-winner"><span class="sn-kicker">' + esc(t('wheelDecided')) + '</span><div class="sn-board-poster">' + poster(b.winner.Id) + '</div><strong>' + esc(b.winner.Title) + '</strong></div>';
    }
    h += '<span class="sn-label">' + esc(t('boardMatches')) + ' · ' + d.Matches.length + '</span>';
    if (!d.Matches.length) h += '<p class="sn-help">' + esc(t('boardNoMatches')) + '</p>';
    h += '<div class="sn-board-grid">';
    d.Matches.slice().reverse().forEach(function (c, i) {
      h += '<div class="sn-board-tile' + (i === 0 && party ? ' new' : '') + '"><span class="sn-thumb">' + poster(c.Id) + '</span><span>' + esc(c.Title) + '</span></div>';
    });
    return h + '</div></div></div>';
  }

  // The wheel: one slice per match, pointer at the top. Rotation is applied by wheelSpinAnim().
  var WHEEL_COLORS = ['#6D5AE6', '#E5677A', '#2E8F7E', '#F2B84B', '#3F7FD9', '#B35BD6', '#D9793F', '#4BAF6A', '#8A8FA3', '#C2475A', '#5A6AE6', '#1F9DB0'];
  function wheelSvg(w, size) {
    var n = w.Items.length, r = 100, seg = 360 / n, parts = [];
    function pt(a, rad) { var x = (a - 90) * Math.PI / 180; return [(rad * Math.cos(x)).toFixed(2), (rad * Math.sin(x)).toFixed(2)]; }
    w.Items.forEach(function (c, i) {
      var a0 = i * seg, a1 = (i + 1) * seg, p0 = pt(a0, r), p1 = pt(a1, r), large = seg > 180 ? 1 : 0;
      parts.push('<path d="M0 0 L' + p0[0] + ' ' + p0[1] + ' A' + r + ' ' + r + ' 0 ' + large + ' 1 ' + p1[0] + ' ' + p1[1] + ' Z" fill="' + WHEEL_COLORS[i % WHEEL_COLORS.length] + '" stroke="#0E1018" stroke-width="1"/>');
      if (n > 16) return; // too many slices for readable labels: colours only
      var mid = a0 + seg / 2, title = c.Title.length > 14 ? c.Title.slice(0, 13) + '…' : c.Title;
      parts.push('<text transform="rotate(' + (mid - 90).toFixed(2) + ') translate(56 0)" text-anchor="middle" dominant-baseline="middle" font-size="' + (n > 12 ? 5.5 : n > 8 ? 7 : 8.5) + '" font-weight="700" fill="#fff">' + esc(title) + '</text>');
    });
    return '<div class="sn-wheel" style="width:' + size + 'px;height:' + size + 'px"><svg viewBox="-104 -104 208 208" width="' + size + '" height="' + size + '" aria-hidden="true">' +
      '<g class="sn-wheel-rot" data-wheel="' + w.Id + '">' + parts.join('') + '<circle r="14" fill="#0E1018" stroke="#fff" stroke-width="2"/></g>' +
      '</svg><span class="sn-wheel-pin" aria-hidden="true"></span></div>' +
      (n > 16 ? '<p class="sn-meta" style="text-align:center">' + esc(t('wheelMany', { n: n })) + '</p>' : '');
  }
  // Spin to the winner (same result on every device: the server decided it).
  function wheelSpinAnim(root, w, done) {
    var g = root && root.querySelector('.sn-wheel-rot[data-wheel="' + w.Id + '"]');
    if (w.Winner < 0) return false;
    if (!g) { setTimeout(done, 0); return false; }   // no wheel on screen: straight to who won
    var seg = 360 / w.Items.length, centre = (w.Winner + 0.5) * seg;
    var angle = w.Turns * 360 + (360 - centre);
    g.style.transition = 'none'; g.style.transform = 'rotate(0deg)';
    requestAnimationFrame(function () {
      requestAnimationFrame(function () {
        g.style.transition = 'transform 5.2s cubic-bezier(.12,.72,.16,1)';
        g.style.transform = 'rotate(' + angle + 'deg)';
      });
    });
    setTimeout(done, 5600);
    return true;
  }
  function wheelShow() {
    var w = S.session && S.session.Wheel;
    if (!w) return;
    if (!(S.root && S.root.parentNode)) { S.lang = resolveLang(); ensureRoot(); lockPage(); safe(showEntry); }
    if (!S.layer || S.layer.type !== 'wheel') {
      if (S.layer && S.layer.type !== 'menu' && S.layer.type !== 'scan') S.queue.unshift(S.layer);
      S.layer = { type: 'wheel' };
    }
    if (S.wheelAnimating) return;
    render();
    if (w.Winner >= 0 && S.wheelSpun !== w.Id) {
      S.wheelSpun = w.Id;
      S.wheelAnimating = true;
      try { if (navigator.vibrate) navigator.vibrate([30, 60, 30]); } catch (e) { /* none */ }
      wheelSpinAnim(S.root, w, function () {
        S.wheelAnimating = false;
        if (!S.session) return;
        var card = w.Items[w.Winner], entry = entryById(card.Id) || { Card: card };
        S.layer = { type: 'match', entry: entry, wheel: true };
        render();
        api('Sessions/' + S.session.Code + '/Wheel/Close', 'POST').catch(function () {});
      });
    } else if (w.Winner < 0) {
      wheelFastPoll();
    }
  }
  function wheelFastPoll() {
    if (S.wheelTimer) return;
    S.wheelTimer = setTimeout(function () {
      S.wheelTimer = null;
      if (S.layer && S.layer.type === 'wheel' && S.session && S.session.Wheel && S.session.Wheel.Winner < 0) pollOnce();
    }, 1000);
  }
  // Hold to charge: the bar goes up and down; let go at the right moment.
  function wheelHoldStart(btn) {
    var t0 = performance.now(), power = 0, live = true;
    btn.textContent = t('wheelRelease');
    function step(now) {
      if (!live) return;
      var x = ((now - t0) / 900) % 2;
      power = Math.round((x < 1 ? x : 2 - x) * 100);
      var fill = S.root.querySelector('.sn-power-fill');   // redrawn when someone else pushes meanwhile
      if (fill) fill.style.width = power + '%';
      requestAnimationFrame(step);
    }
    requestAnimationFrame(step);
    function end() {
      if (!live) return;
      live = false;
      window.removeEventListener('pointerup', end, true);
      window.removeEventListener('pointercancel', end, true);
      var w = S.session && S.session.Wheel;
      if (!w) return;
      api('Sessions/' + S.session.Code + '/Wheel/Push', 'POST', { Id: w.Id, Power: Math.max(1, power) })
        .then(function (r) { if (r) S.session.Wheel = r; wheelShow(); })
        .catch(function () { showToast(t('guestErr')); render(); });
    }
    window.addEventListener('pointerup', end, true);
    window.addEventListener('pointercancel', end, true);
  }

  // Celebration: popcorn and confetti falling over the match (plain CSS, skipped with reduced motion).
  function confetti() {
    var colors = ['#6D5AE6', '#F2B84B', '#7FD1C1', '#E5677A', '#FFFFFF'];
    var h = '<div class="sn-confetti" aria-hidden="true">';
    for (var i = 0; i < 42; i++) {
      var left = Math.random() * 100, delay = Math.random() * 0.9, dur = 2.2 + Math.random() * 1.6;
      var spin = Math.round(Math.random() * 720 - 360), drift = Math.round(Math.random() * 120 - 60);
      var style = 'left:' + left.toFixed(1) + '%;animation-delay:' + delay.toFixed(2) + 's;animation-duration:' + dur.toFixed(2) + 's;--sn-spin:' + spin + 'deg;--sn-drift:' + drift + 'px;';
      h += '<span class="sn-bit" style="' + style + 'background:' + colors[i % colors.length] + '"></span>';
    }
    return h + '</div>';
  }
  function showQueued() {
    var next = S.queue.shift();
    // Several matches at once (someone finished early, votes arriving together): one pop-up for all.
    if (next && next.type === 'match' && S.queue.some(function (q) { return q.type === 'match'; })) {
      var group = [next.entry];
      S.queue = S.queue.filter(function (q) { if (q.type === 'match') { group.push(q.entry); return false; } return true; });
      next = { type: 'matches', entries: group.filter(Boolean) };
    }
    if (next) { S.layer = next; render(); if (next.type === 'syncInvite') syncCountdown(next); }
  }
  // A SyncPlay invite joins by itself after a few seconds, unless "Not now" is tapped.
  function syncCountdown(L) {
    if (L.timer) return;
    L.count = 5;
    L.timer = setInterval(function () {
      if (S.layer !== L) { clearInterval(L.timer); return; }
      L.count--;
      if (L.count <= 0) {
        clearInterval(L.timer);
        var btn = S.root && S.root.querySelector('[data-a="syncJoin"]');
        if (btn) btn.click();
        return;
      }
      render();
    }, 1000);
  }

  /* ---------------------------------------------------------------- votes */
  // On the card on top, or on the title a pop-up is about: the titles may have changed behind it.
  function vote(kind, message, about) {
    var i = currentIndex(), entry = about ? entryById(about) : i >= 0 ? S.deck[i] : null;
    if (!entry || entry.MyVote) { if (about) { S.layer = null; render(); } return; }
    var code = S.session.Code, id = entry.Card.Id;
    var dir = kind === 'nope' ? -1 : 1;
    // Move on at once: the card flies away while the next one slides forward.
    var card = topCard();
    entry.MyVote = kind;
    S.voted[id] = { kind: kind, at: Date.now() };
    S.layer = null;
    flyOut(card && card.getAttribute('data-id') === entry.Card.Id ? card : null, dir);
    updateSwipe();
    api('Sessions/' + code + '/Vote', 'POST', { ItemId: id, Kind: kind, Message: message || null })
      .then(function (r) {
        if (!S.session || S.session.Code !== code) return;
        entry = entryById(id) || entry;
        S.session.SuperLikesLeft = r.SuperLikesLeft;
        S.session.UndoLeft = r.UndoLeft;
        if (isSolo()) {
          entry.Matched = kind !== 'nope';
          syncMatches(entry.Card.Id, entry.Matched);
        } else if (r.NewMatch) {
          entry.Matched = true;
          syncMatches(entry.Card.Id, true);
          S.queue.push({ type: 'match', entry: entry });
        } else if (kind === 'nope') {
          entry.Matched = false;
          syncMatches(entry.Card.Id, false);
        }
        if (r.AlreadyRejectedBy) {
          S.queue.push({ type: 'heartbreak', from: r.AlreadyRejectedBy, title: entry.Card.Title, item: entry.Card.Id, line: heartbreakLine() });
        }
        refreshActions();
        refreshHeader();
        setTimeout(function () { if (!S.layer) showQueued(); }, REDUCE ? 0 : 280);
      })
      .catch(function (e) {
        if (!S.session || S.session.Code !== code) return;
        delete S.voted[id];
        (entryById(id) || entry).MyVote = null;
        showToast(errorText(e)); render(true);
      });
  }
  // Vote on a title outside the swipe (possible matches, second thoughts).
  function voteItem(id, kind, done) {
    var entry = entryById(id);
    return api('Sessions/' + S.session.Code + '/Vote', 'POST', { ItemId: id, Kind: kind, Message: null })
      .then(function (r) {
        S.session.SuperLikesLeft = r.SuperLikesLeft;
        S.session.UndoLeft = r.UndoLeft;
        if (entry) entry.MyVote = kind;
        S.voted[id] = { kind: kind, at: Date.now() };
        if (r.NewMatch) {
          syncMatches(id, true);
          if (entry) entry.Matched = true;
          S.layer = { type: 'match', entry: entry || { Card: (S.near || []).map(function (n) { return n.Card; }).filter(function (c) { return c.Id === id; })[0] } };
          if (S.view === 'near') loadNear(true);
          render();
        } else {
          if (done) showToast(done);
          if (S.view === 'near') loadNear(true); else render();
        }
      })
      .catch(function (e) { showToast(errorText(e)); });
  }
  function syncMatches(id, on) {
    var list = S.session.Matches || [];
    var at = list.indexOf(id);
    if (on && at < 0) list.push(id);
    if (!on && at >= 0) list.splice(at, 1);
    S.session.Matches = list;
  }

  function tryNope(about) {
    var i = currentIndex(), entry = about ? entryById(about) : i >= 0 ? S.deck[i] : null;
    if (!entry) { if (about) render(); return; }
    if (!isSolo() && entry.SuperFrom && entry.SuperFrom.length) {
      snapBack();
      S.layer = { type: 'confirmNope', entry: entry };
      render();
      return;
    }
    vote('nope', null, about);
  }

  function undo() {
    if (S.busy || !S.session || !S.session.UndoLeft) return;
    S.busy = true;
    api('Sessions/' + S.session.Code + '/Undo', 'POST').then(function (r) {
      var entry = entryById(r.ItemId);
      delete S.voted[r.ItemId];
      if (entry) { entry.MyVote = null; entry.Matched = false; }
      syncMatches(r.ItemId, false);
      S.session.UndoLeft = r.UndoLeft;
      S.session.SuperLikesLeft = r.SuperLikesLeft;
      S.busy = false; S.layer = null;
      if (S.view !== 'swipe') S.view = 'swipe';
      render();
    }).catch(function (e) { S.busy = false; showToast(errorText(e)); });
  }

  function reloadDeck() {
    var code = S.session.Code, asked = Date.now();
    return api('Sessions/' + code + '/Deck?lang=' + S.lang).then(function (deck) {
      if (!S.session || S.session.Code !== code) return;
      S.deck = deck || [];
      // What was voted while the answer was on its way isn't in it: those cards would come back.
      S.deck.forEach(function (d) { var v = S.voted[d.Card.Id]; if (v && !d.MyVote && v.at >= asked - 5000) d.MyVote = v.kind; });
      if (!S.layer && S.view === 'swipe') render();
    });
  }

  /* ---- QR scanning: live camera where the page may use it, otherwise a photo ---- */
  var scan = { stream: null, timer: null };

  function loadQrDecoder() {
    if (window.jsQR) return Promise.resolve(window.jsQR);
    if (scan.loading) return scan.loading;
    scan.loading = new Promise(function (resolve, reject) {
      var el = document.createElement('script');
      el.src = url('jsqr.js');
      el.onload = function () { window.jsQR ? resolve(window.jsQR) : reject(new Error('jsqr')); };
      el.onerror = reject;
      document.head.appendChild(el);
    });
    return scan.loading;
  }

  function codeFromText(text) {
    var m = /popcornmatch=([A-Za-z0-9]{4,8})/.exec(text || '') || /^\s*([A-Za-z0-9]{4,8})\s*$/.exec(text || '');
    return m ? m[1].toUpperCase() : null;
  }

  function onScanned(text) {
    var code = codeFromText(text);
    stopScan();
    S.layer = null;
    if (!code) { render(); showToast(t('scanWrong')); return; }
    try { if (navigator.vibrate) navigator.vibrate(60); } catch (e) { /* no vibration */ }
    showToast(t('scanFound'));
    joinSession(code);
  }

  function decodeCanvas(canvas) {
    var ctx = canvas.getContext('2d', { willReadFrequently: true });
    var img = ctx.getImageData(0, 0, canvas.width, canvas.height);
    var hit = window.jsQR && window.jsQR(img.data, img.width, img.height, { inversionAttempts: 'attemptBoth' });
    return hit ? hit.data : null;
  }

  function startScan() {
    var canLive = window.isSecureContext && navigator.mediaDevices && navigator.mediaDevices.getUserMedia;
    if (!canLive) { S.layer = { type: 'scanHow' }; render(); return; }
    S.layer = { type: 'scan' };
    render();
    loadQrDecoder().catch(function () {});
    navigator.mediaDevices.getUserMedia({ video: { facingMode: { ideal: 'environment' } }, audio: false }).then(function (stream) {
      if (!S.layer || S.layer.type !== 'scan') { stream.getTracks().forEach(function (tr) { tr.stop(); }); return; }
      scan.stream = stream;
      var video = S.root.querySelector('.sn-scan-video');
      video.srcObject = stream;
      try { var pl = video.play(); if (pl && pl.catch) pl.catch(function () {}); } catch (e) { /* autoplay */ }
      var round = 0;
      var detector = null;
      try { if ('BarcodeDetector' in window) detector = new window.BarcodeDetector({ formats: ['qr_code'] }); } catch (e) { detector = null; }
      var canvas = document.createElement('canvas');
      var busy = false;
      scan.timer = setInterval(function () {
        if (busy || !video.videoWidth) return;
        busy = true;
        var done = function () { busy = false; };
        if (detector) {
          detector.detect(video).then(function (codes) {
            if (codes && codes[0]) onScanned(codes[0].rawValue);
          }).catch(function () { detector = null; }).then(done);
          return;
        }
        if (!window.jsQR) { done(); return; }
        // Every other frame: the middle of the picture at full detail, for a QR on a small screen.
        var vw = video.videoWidth, vh = video.videoHeight, ctx = canvas.getContext('2d', { willReadFrequently: true });
        if (round++ % 2) {
          var side = Math.round(Math.min(vw, vh) * 0.7), out = Math.min(side, 720);
          canvas.width = out; canvas.height = out;
          ctx.drawImage(video, (vw - side) / 2, (vh - side) / 2, side, side, 0, 0, out, out);
        } else {
          var w = Math.min(640, vw), h = Math.round(vh * w / vw);
          canvas.width = w; canvas.height = h;
          ctx.drawImage(video, 0, 0, w, h);
        }
        var text = decodeCanvas(canvas);
        done();
        if (text) onScanned(text);
      }, 250);
    }).catch(function () {
      stopScan();
      showToast(t('scanNoCamera'));
    });
  }

  function stopScan() {
    if (scan.timer) clearInterval(scan.timer);
    scan.timer = null;
    if (scan.stream) scan.stream.getTracks().forEach(function (tr) { tr.stop(); });
    scan.stream = null;
  }

  // Works without HTTPS: the phone's own camera takes a photo, and we read the QR in it.
  function scanFromPhoto() {
    var input = document.createElement('input');
    input.type = 'file';
    input.accept = 'image/*';
    input.setAttribute('capture', 'environment');
    input.style.display = 'none';
    input.addEventListener('change', function () {
      var file = input.files && input.files[0];
      input.remove();
      if (!file) return;
      Promise.all([loadQrDecoder(), new Promise(function (resolve, reject) {
        var img = new Image();
        img.onload = function () { resolve(img); };
        img.onerror = reject;
        img.src = URL.createObjectURL(file);
      })]).then(function (res) {
        var img = res[1];
        var text = null;
        [1400, 900, 600].some(function (max) {
          var scale = Math.min(1, max / Math.max(img.naturalWidth, img.naturalHeight));
          var c = document.createElement('canvas');
          c.width = Math.round(img.naturalWidth * scale); c.height = Math.round(img.naturalHeight * scale);
          c.getContext('2d', { willReadFrequently: true }).drawImage(img, 0, 0, c.width, c.height);
          text = decodeCanvas(c);
          return !!text;
        });
        URL.revokeObjectURL(img.src);
        if (text) onScanned(text); else { S.layer = null; render(); showToast(t('scanNotFound')); }
      }).catch(function () { showToast(t('scanNotFound')); });
    });
    document.body.appendChild(input);
    input.click();
  }

  function loadNear(keep) {
    if (!keep) { S.near = null; S.view = 'near'; render(); }
    api('Sessions/' + S.session.Code + '/Near').then(function (list) {
      S.near = list || [];
      if (S.view === 'near') render();
    }).catch(function (e) { S.near = []; render(); showToast(errorText(e)); });
  }

  function moreCards() {
    if (S.busy || !S.session) return;
    S.busy = true; render();
    api('Sessions/' + S.session.Code + '/More', 'POST').then(function (n) {
      S.busy = false;
      return reloadDeck().then(function () { S.view = 'swipe'; render(); showToast(t('moreAddedMe', { n: n })); });
    }).catch(function (e) { S.busy = false; render(); showToast(errorText(e)); });
  }

  // After the titles changed; if they don't arrive, again at the next round.
  function freshDeck() {
    S.deckOld = false;
    reloadDeck().catch(function () { S.deckOld = true; });
  }

  function restartDeck() {
    if (S.busy || !S.session) return;
    S.busy = true;
    api('Sessions/' + S.session.Code + '/Reset', 'POST').then(function (state) {
      S.session = state;
      return api('Sessions/' + state.Code + '/Deck?lang=' + S.lang);
    }).then(function (deck) {
      S.deck = deck || []; S.voted = {};
      S.busy = false; S.layer = null; S.view = 'swipe';
      render();
      showToast(t('restarted'));
    }).catch(function (e) { S.busy = false; showToast(errorText(e)); });
  }

  function toggleSave(id) {
    var entry = entryById(id);
    if (!entry) return;
    api('WatchLater/' + id + '?lang=' + S.lang, 'POST').then(function (saved) {
      entry.Saved = !!saved;
      showToast(t(saved ? 'saved' : 'unsaved', { list: listName() }));
      render();
    }).catch(function (e) { showToast(errorText(e)); });
  }

  function pickForMe() {
    api('Sessions/' + S.session.Code + '/Pick').then(function (card) {
      S.layer = { type: 'match', entry: entryById(card.Id) || { Card: card }, picked: true };
      render();
    }).catch(function (e) { showToast(errorText(e)); });
  }

  function showDevices(entry) {
    S.layer = { type: 'devices', entry: entry, list: null };
    render();
    var id = deviceId();
    api('Devices' + (id ? '?deviceId=' + encodeURIComponent(id) : '')).then(function (list) {
      if (S.layer && S.layer.type === 'devices') { S.layer.list = list || []; render(); }
    }).catch(function () { if (S.layer && S.layer.type === 'devices') { S.layer.list = []; render(); } });
  }
  function playOn(sessionId, name) {
    var entry = S.layer && S.layer.entry;
    if (!entry) return;
    api('Play', 'POST', { ItemId: entry.Card.Id, TargetSessionId: sessionId, DeviceId: deviceId() }).then(function () {
      S.layer = null; showToast(t('playing', { device: name })); render();
    }).catch(function (e) { showToast(errorText(e)); });
  }
  function watchHere(entry) { openItem(entry.Card.Id); }
  function openItem(id) {
    close();
    var c = client();
    var serverId = c && typeof c.serverId === 'function' ? c.serverId() : '';
    location.hash = '#/details?id=' + id + (serverId ? '&serverId=' + serverId : '');
  }

  function joinLink(code) {
    return location.origin + location.pathname + '#/home?popcornmatch=' + code;
  }

  function qrSvg(text, size) {
    try {
      var qr = qrcode(0, 'M');
      qr.addData(text);
      qr.make();
      var n = qr.getModuleCount(), m = 2, path = '';
      for (var r = 0; r < n; r++) {
        for (var c = 0; c < n; c++) {
          if (qr.isDark(r, c)) path += 'M' + (c + m) + ' ' + (r + m) + 'h1v1h-1z';
        }
      }
      var total = n + 2 * m;
      return '<svg width="' + size + '" height="' + size + '" viewBox="0 0 ' + total + ' ' + total + '" shape-rendering="crispEdges" role="img" aria-label="' +
        esc(t('qrAlt', { code: S.session ? S.session.Code : '' })) + '"><rect width="' + total + '" height="' + total + '" fill="#fff"/><path fill="#0E1018" d="' + path + '"/></svg>';
    } catch (e) { return ''; }
  }

  function shareLink() {
    var link = joinLink(S.session.Code);
    if (navigator.share) {
      navigator.share({ title: 'Popcorn Match', text: t('sessionCode') + ': ' + S.session.Code, url: link }).catch(function () {});
    } else copyText(link);
  }
  // Pages without https (most servers at home) have no clipboard: there the old way still works, and if it doesn't
  // the text is shown.
  function copyText(text) {
    var old = function () {
      var box = document.createElement('textarea'), ok = false;
      box.value = text;
      box.setAttribute('readonly', '');
      box.style.cssText = 'position:fixed;top:0;left:0;opacity:0;font-size:16px';
      (S.root || document.body).appendChild(box);
      box.select();
      box.setSelectionRange(0, text.length);
      try { ok = document.execCommand('copy'); } catch (e) { ok = false; }
      box.remove();
      showToast(ok ? t('copied') : text);
    };
    if (navigator.clipboard && navigator.clipboard.writeText) navigator.clipboard.writeText(text).then(function () { showToast(t('copied')); }, old);
    else old();
  }

  /* ---------------------------------------------------------------- toast */
  function showToast(text) {
    S.toast = text;
    clearTimeout(S.toastTimer);
    S.toastTimer = setTimeout(function () { S.toast = ''; renderToast(); }, 2600);
    renderToast();
  }
  function renderToast() {
    if (!S.root) return;
    var el = S.root.querySelector('.sn-toast');
    if (el) el.remove();
    if (!S.toast) return;
    var screen = S.root.querySelector('.sn-screen');
    if (!screen) return;
    var div = document.createElement('div');
    div.className = 'sn-toast';
    div.setAttribute('role', 'status');
    div.textContent = S.toast;
    screen.appendChild(div);
  }

  /* ---------------------------------------------------------------- views */
  function viewHtml() {
    if (S.view === 'guestJoin' || S.view === 'guestWait' || S.view === 'guestDone') return viewGuest();
    if (GUEST && (S.view === 'start' || S.view === 'lobby')) return viewGuest();
    if (S.view === 'board') return viewBoard();
    if (S.view === 'start') return viewStart();
    if (S.view === 'lobby') return viewLobby();
    if (S.view === 'past') return viewPast();
    if (S.view === 'list') return viewList();
    if (S.view === 'near') return viewNear();
    return viewSwipe();
  }

  // Rebuilds only what changed: overlays live in their own layer, and the swipe
  // screen is updated in place, so posters are not reloaded at every tap.
  // What a redraw must not lose: where a list was, who is typing, the camera. Lists and typing only on the same
  // screen (or the same pop-up): a new one starts from the top.
  function hold(box, same, sameLayer) {
    var lists = {}, at = document.activeElement, typing = null;
    [['.sn-scroll', same], ['.sn-board-side', same], ['.sn-board-main', same], ['.sn-sheet', sameLayer], ['.sn-layer.full', sameLayer], ['.sn-coll-list', sameLayer], ['.sn-many', sameLayer]].forEach(function (x) {
      var el = x[1] && box.querySelector(x[0]);
      if (el && el.scrollTop > 0) lists[x[0]] = el.scrollTop;
    });
    if (isTyping(at) && box.contains(at)) typing = { id: at.id, from: at.selectionStart, to: at.selectionEnd };
    var video = scan.stream && box.querySelector('.sn-scan-video');
    return function () {
      Object.keys(lists).forEach(function (k) { var el = box.querySelector(k); if (el) el.scrollTop = lists[k]; });
      var shown = video && box.querySelector('.sn-scan-video');
      if (shown && shown !== video) {
        shown.parentNode.replaceChild(video, shown);
        try { var pl = video.play(); if (pl && pl.catch) pl.catch(function () {}); } catch (e) { /* autoplay */ }
      }
      var field = typing && document.getElementById(typing.id);
      if (!field) return false;
      field.focus({ preventScroll: true });
      try { field.setSelectionRange(typing.from, typing.to); } catch (e) { /* not a text field */ }
      return true;
    };
  }
  function isTyping(el) { return !!el && el.tagName === 'INPUT' && el.type !== 'checkbox' && !!el.id && !!S.root && S.root.contains(el); }
  // Something new for the start screen came from the server: not in the middle of a word (on a phone the keyboard
  // would close), but at the next round.
  function renderNews(changed) {
    S.stale = S.stale || changed;
    if (!S.stale || !(S.root && S.root.parentNode) || (S.view !== 'start' && S.view !== 'past') || (isTyping(document.activeElement) && Date.now() - S.typed < 4000)) return;
    S.stale = false;
    render();
  }

  function render(full) {
    if (!S.root) return;
    var screen = S.root.querySelector('.sn-screen');
    if (!full && screen && S.view === 'swipe' && S.rendered === 'swipe' && S.root.querySelector('.sn-stack')) {
      updateSwipe();
      return;
    }
    var html = viewHtml();
    if (!full && screen && S.view === S.rendered && html === S.renderedHtml) {
      renderLayer();
      return;
    }
    var restore = hold(S.root, S.view === S.rendered, S.layer === S.layerShown);
    S.rendered = S.view;
    S.renderedHtml = html;
    S.layerShown = S.layer;
    S.root.innerHTML = '<div class="sn-screen' + (S.view === 'board' ? ' sn-wide' : '') + '">' + html + '<div class="sn-layer-host">' + layerHtml() + '</div></div>';
    renderToast();
    if (S.view === 'swipe') { var top = topCard(); if (top) bindDrag(top); preload(currentIndex()); }
    if (!restore()) focusLayer();
  }

  function renderLayer() {
    var host = S.root && S.root.querySelector('.sn-layer-host');
    if (!host) return;
    var html = layerHtml();
    if (host.getAttribute('data-html') === html) return;
    var restore = hold(host, false, S.layer === S.layerShown);
    S.layerShown = S.layer;
    host.setAttribute('data-html', html);
    host.innerHTML = html;
    if (!restore()) focusLayer();
  }

  function focusLayer() {
    var focus = S.root.querySelector('.sn-layer-host [data-autofocus]') || S.root.querySelector('[data-autofocus]');
    if (focus) focus.focus({ preventScroll: true });
  }

  function refreshActions() {
    if (!S.root || S.view !== 'swipe') return;
    var actions = S.root.querySelector('.sn-actions');
    if (actions) actions.outerHTML = actionsHtml(deckPosition().top);
  }

  function refreshHeader() {
    if (!S.root || S.view !== 'swipe') return;
    var top = S.root.querySelector('.sn-top');
    if (top) top.outerHTML = swipeHeader();
  }

  function viewStart() {
    var f = S.form, cfg = S.cfg || {};
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="close" aria-label="' + esc(t('close')) + '">' + I.close + '</button>' +
      '<div class="sn-top-text"><h1>' + esc(t('newSession')) + '</h1></div></div><div class="sn-scroll">';
    if (f.resume) h += '<button class="sn-secondary" data-a="join" data-v="' + esc(f.resume) + '">' + esc(t('resume', { code: f.resume })) + '</button>';
    var all = (S.open || []).filter(function (o) { return o.Code !== f.resume || o.CanClose; });
    var live = all.filter(function (o) { return !o.Solo || o.CanClose; });
    var mine = live.filter(function (o) { return o.CanClose; });
    if (live.length) {
      h += '<div class="sn-box"><span class="sn-label" style="color:var(--sn-text);font-size:15px">' + esc(t('openTitle')) + '</span>' +
        '<p class="sn-meta">' + esc(t('openHelp')) + '</p>';
      live.forEach(function (o) {
        var bits = [o.ItemType === 'Series' ? t('series') : t('movies')];
        if (o.MaxRuntimeMinutes) bits.push('≤ ' + runtime(o.MaxRuntimeMinutes));
        h += '<div class="sn-open-row"><span class="sn-open-text"><strong>' + esc(o.Solo ? t('openSolo') : t('openOf', { host: o.Host || '?' })) + '</strong>' +
          '<span class="sn-meta">' + esc((o.Names || []).join(', ')) + '</span>' +
          '<span class="sn-meta">' + esc(bits.join(' · ')) + '</span></span>' +
          (o.Solo ? '' : '<button class="sn-primary sn-open-btn" data-a="' + (o.InIt ? 'join' : 'joinOpen') + '" data-v="' + esc(o.Code) + '">' + esc(o.InIt ? t('openBack') : t('openEnter')) + '</button>') +
          (o.Solo ? '' : '<button class="sn-secondary sn-open-btn sn-open-close" data-a="boardOpen" data-v="' + esc(o.Code) + '" title="' + esc(t('boardBtn')) + '" aria-label="' + esc(t('boardBtn')) + '">' + I.tv + '</button>') +
          (o.CanClose ? '<button class="sn-secondary sn-open-btn sn-open-close" data-a="closeOpen" data-v="' + esc(o.Code) + '">' + esc(t('openClose')) + '</button>' : '') + '</div>';
      });
      if (mine.length > 1) h += '<button class="sn-secondary" data-a="closeAllOpen">' + esc(t('openCloseAll', { n: mine.length })) + '</button>';
      h += '</div>';
    }
    if (cfg.EnableSoloMode) {
      h += '<div class="sn-field"><span class="sn-label">' + esc(t('withWho')) + '</span><div class="sn-seg">' +
        '<button data-a="mode" data-v="group" aria-pressed="' + (f.mode === 'group') + '">' + I.group + esc(t('together')) + '</button>' +
        '<button data-a="mode" data-v="solo" aria-pressed="' + (f.mode === 'solo') + '">' + I.person + esc(t('alone')) + '</button></div></div>';
    }
    if (f.mode !== 'solo') {
      h += '<div class="sn-field"><label class="sn-label" for="sn-name">' + esc(t('yourName')) + '</label>' +
        '<input id="sn-name" class="sn-input sn-name" maxlength="24" autocomplete="nickname" placeholder="' + esc(t('namePlaceholder')) + '" value="' + esc(f.name || '') + '" data-c="name">' +
        '<p class="sn-meta">' + esc(t('nameHelp')) + '</p></div>';
      h += '<div class="sn-box"><label class="sn-label" for="sn-code" style="color:var(--sn-text);font-size:15px">' + esc(t('haveCode')) + '</label>' +
        '<p class="sn-meta">' + esc(t('joinHelp')) + '</p><div class="sn-join">' +
        '<input id="sn-code" class="sn-input" maxlength="8" autocomplete="off" autocapitalize="characters" placeholder="' + esc(t('codePlaceholder')) + '" value="' + esc(f.code) + '" data-c="code">' +
        '<button class="sn-secondary" style="width:auto" data-a="joinTyped"' + (f.code ? '' : ' disabled') + '>' + esc(t('join')) + '</button></div>' +
        '<button class="sn-secondary" data-a="scan">' + I.camera + esc(t('scanQr')) + '</button></div>' +
        '<h2 style="font-size:17px;margin-top:4px">' + esc(t('startNew')) + '</h2>';
    }
    h += '<div class="sn-field"><span class="sn-label">' + esc(t('what')) + '</span><div class="sn-seg">' +
      '<button data-a="type" data-v="Movie" aria-pressed="' + (f.itemType === 'Movie') + '">' + esc(t('movies')) + '</button>' +
      '<button data-a="type" data-v="Series" aria-pressed="' + (f.itemType === 'Series') + '">' + esc(t('series')) + '</button></div></div>';
    if (S.genres.length) {
      h += '<div class="sn-field"><span class="sn-label">' + esc(t('genres')) + '</span><div class="sn-chips">' +
        '<button class="sn-chip" data-a="genre" data-v="" aria-pressed="' + (f.genres.length === 0) + '">' + esc(t('all')) + '</button>';
      S.genres.slice(0, 14).forEach(function (g) {
        h += '<button class="sn-chip" data-a="genre" data-v="' + esc(g) + '" aria-pressed="' + (f.genres.indexOf(g) >= 0) + '">' + esc(g) + '</button>';
      });
      h += '</div></div>';
    }
    if (f.itemType === 'Movie') {
      h += '<div class="sn-field"><span class="sn-label">' + esc(t('maxRuntime')) + '</span><div class="sn-opts">';
      [90, 120, 150, 0].forEach(function (m) {
        h += '<button class="sn-opt" data-a="runtime" data-v="' + m + '" aria-pressed="' + ((f.maxRuntime || 0) === m) + '">' + esc(m ? runtime(m) : t('any')) + '</button>';
      });
      h += '</div></div>';
    }
    h += '<label class="sn-toggle"><span>' + esc(t(f.mode === 'solo' ? 'unwatchedSolo' : 'unwatched')) + '</span><input type="checkbox" data-c="unwatched"' + (f.unwatched ? ' checked' : '') + '></label>';
    if (f.mode !== 'solo') h += '<p class="sn-meta">' + esc(t('unwatchedHelp')) + '</p>';
    if (f.mode === 'solo') {
      h += '<div class="sn-box"><p class="sn-help">' + esc(t('soloHow')) + '</p></div>';
    } else {
      h += '<p class="sn-meta">' + esc(t('startNewHelp')) + '</p>';
    }
    if ((S.past || []).length) h += '<button class="sn-secondary" data-a="past">' + esc(t('pastBtn')) + '</button>';
    h += '</div><div class="sn-bottom"><button class="sn-primary" data-a="create"' + (S.busy ? ' disabled' : '') + '>' +
      esc(S.busy ? t('loading') : (f.mode === 'solo' ? t('startSolo') : t('create'))) + '</button></div>';
    return h;
  }

  function viewGuest() {
    var h = '<div class="sn-top"><span style="width:8px"></span><div class="sn-top-text"><h1>Popcorn Match</h1><p>' + esc(t('guestBadge')) + '</p></div></div><div class="sn-scroll" style="justify-content:center;text-align:center;align-items:center">';
    h += '<div class="sn-dialog" style="background:#171A25;border:1px solid var(--sn-line)">';
    if (S.view === 'guestJoin') {
      h += '' +
        '<h2 class="sn-big" style="font-size:24px">' + esc(t('guestWelcome')) + '</h2>' +
        '<p class="sn-help">' + esc(t('guestIntro')) + '</p>' +
        '<label class="sn-label" for="sn-name" style="align-self:flex-start">' + esc(t('yourName')) + '</label>' +
        '<input id="sn-name" class="sn-input sn-name" maxlength="24" autocomplete="nickname" placeholder="' + esc(t('guestNamePh')) + '" value="' + esc(S.form.name || '') + '" data-c="name">' +
        '<button class="sn-primary" data-a="guestJoin"' + (S.busy ? ' disabled' : '') + '>' + esc(S.busy ? t('loading') : t('guestAsk')) + '</button>';
    } else if (S.view === 'guestWait') {
      h += '<span class="sn-wait-dot" aria-hidden="true"></span>' +
        '<h2 class="sn-big" style="font-size:24px">' + esc(t('guestWaitTitle', { host: S.guestHost || '' })) + '</h2>' +
        '<p class="sn-help">' + esc(t('guestWaitText', { host: S.guestHost || '' })) + '</p>' +
        '<button class="sn-secondary" data-a="guestLeave">' + esc(t('cancel')) + '</button>';
    } else {
      var why = { refused: 'guestRefused', removed: 'guestRemoved', ended: 'guestEnded', left: 'guestLeft', bad: 'guestBadLink' }[S.guestEnd] || 'guestEnded';
      h += '' +
        '<p class="sn-help" style="font-size:16px">' + esc(t(why)) + '</p>';
    }
    return h + '</div></div>';
  }

  function hhmm(iso) {
    try { return new Date(iso).toLocaleTimeString(S.lang, { hour: '2-digit', minute: '2-digit' }); } catch (e) { return ''; }
  }
  function guestLink(token) { return url('Guest') + '#' + token; }

  // Host only: invite people without an account. The QR holds a one-hour invite; each guest
  // still has to be let in by the host.
  function guestsBox() {
    var s = S.session;
    if (!S.cfg || !S.cfg.EnableGuests || !amHost() || isSolo()) return '';
    var h = '<div class="sn-box" style="align-items:center;text-align:center"><span class="sn-label" style="color:var(--sn-text);font-size:15px">' + esc(t('guestsTitle')) + '</span>';
    var inv = S.guestInvite && s.GuestsOpen ? S.guestInvite : null;
    if (inv) {
      h += '<div style="background:#fff;border-radius:16px;padding:8px;line-height:0">' + qrSvg(guestLink(inv.token), 200) + '</div>' +
        '<span class="sn-meta">' + esc(t('guestsUntil', { time: hhmm(inv.until) })) + '</span>';
    } else if (s.GuestsOpen) {
      h += '<p class="sn-meta">' + esc(t('guestsLost', { time: hhmm(s.GuestsUntil) })) + '</p>';
    }
    h += '<p class="sn-help">' + esc(t('guestsHelp')) + '</p>';
    (s.PendingGuests || []).forEach(function (g) {
      h += '<div class="sn-row" style="width:100%"><span style="flex:1;text-align:left">' + esc(g.Name) + ' <span class="sn-meta">· ' + esc(t('guestWaitingList')) + '</span></span>' +
        '<button class="sn-chip-btn" data-a="guestYes" data-v="' + esc(g.Id) + '">' + esc(t('guestLetIn')) + '</button>' +
        '<button class="sn-chip-btn" data-a="guestNo" data-v="' + esc(g.Id) + '">' + esc(t('guestNo')) + '</button></div>';
    });
    h += '<button class="sn-secondary" data-a="guestsOpen">' + esc(s.GuestsOpen ? t('guestsRenew') : t('guestsOpen')) + '</button>';
    if (s.GuestsOpen) h += '<button class="sn-secondary" style="border:0" data-a="guestsClose">' + esc(t('guestsClose')) + '</button>';
    return h + '</div>';
  }

  function viewLobby() {
    var s = S.session;
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="close" aria-label="' + esc(t('close')) + '">' + I.close + '</button>' +
      '<div class="sn-top-text"><h1>' + esc(t('groupTitle')) + '</h1><p>' + esc(filtersText()) + '</p></div>' +
      '<button class="sn-icon-btn" data-a="menu" aria-label="' + esc(t('menu')) + '">' + I.more + '</button></div><div class="sn-scroll">';
    h += '<div class="sn-box" style="align-items:center;text-align:center">' +
      '<div style="background:#fff;border-radius:16px;padding:8px;line-height:0">' + qrSvg(joinLink(s.Code), 220) + '</div>' +
      '<span class="sn-label">' + esc(t('sessionCode')) + '</span>' +
      '<span class="sn-code">' + esc(s.Code) + '</span><p class="sn-help">' + esc(t('scanHelp')) + '</p>' +
      '<button class="sn-secondary" data-a="share">' + esc(t('share')) + '</button></div>';
    h += guestsBox();
    h += '<div class="sn-field"><span class="sn-label">' + esc(t('inGroup', { n: s.Participants.length })) + '</span>';
    s.Participants.forEach(function (p, i) {
      h += '<div class="sn-row">' + avatar(p, i) + '<span style="flex:1;display:flex;flex-direction:column;gap:2px"><span>' + esc(p.Name) + (p.IsMe ? ' (' + esc(t('you')) + ')' : '') + '</span>' +
        '<span class="sn-meta" style="' + (p.Voted > 0 ? 'color:var(--sn-teal)' : '') + '">' + esc(p.Voted > 0 ? t('swiping', { n: p.Voted }) : t('notStarted')) + '</span></span>' +
        (p.IsHost ? '<span class="sn-meta">' + esc(t('host')) + '</span>' : '') +
        (p.IsGuest ? '<span class="sn-meta">' + esc(t('guestBadge')) + '</span>' : '') +
        (p.IsGuest && amHost() ? '<button class="sn-chip-btn" data-a="guestRemove" data-v="' + esc(p.Name) + '">' + esc(t('guestRemove')) + '</button>' : '') + '</div>';
    });
    h += '<p class="sn-meta">' + esc(t('waiting')) + '</p></div></div>';
    h += '<div class="sn-bottom"><button class="sn-primary" data-a="toSwipe">' + esc(t('startSwiping')) + '</button></div>';
    return h;
  }

  function swipeHeader() {
    var s = S.session;
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="close" aria-label="' + esc(t('close')) + '">' + I.close + '</button>' +
      '<div class="sn-top-text"><h1>' + esc(isSolo() ? t('soloTitle') : t('groupTitle')) + '</h1><p>' + esc(filtersText()) + '</p></div>' +
      '<button class="sn-icon-btn" data-a="menu" aria-label="' + esc(t('menu')) + '">' + I.more + '</button>';
    var matches = (s.Matches || []).length;
    if (isSolo()) {
      h += '<button class="sn-chip-btn" data-a="toList">' + esc(t('done')) + ' <span style="color:var(--sn-accent-text)">♥ ' + matches + '</span></button>';
    } else {
      if (matches) h += '<button class="sn-chip-btn" data-a="toList" aria-label="' + esc(t('yourMatches')) + '">' + I.heartSm + ' ' + matches + '</button>';
      h += '<div class="sn-people">';
      s.Participants.forEach(function (p, i) {
        var likes = !p.IsMe && p.Likes !== null && p.Likes !== undefined
          ? '<span class="sn-person-likes">♥ ' + Math.min(p.Likes, MAX_LIKES_SHOWN) + '</span>' : '';
        h += '<span class="sn-person' + (p.IsMe ? ' me' : '') + '" title="' + esc(p.Name) + '">' + avatar(p, i) + likes + '</span>';
      });
      h += '</div>';
    }
    return h + '</div>';
  }

  function bodyHtml(entry) {
    var c = entry.Card;
    var pills = '';
    if (c.Quality) pills += '<span class="sn-pill">' + esc(c.Quality) + '</span>';
    if (entry.Matched) pills += '<span class="sn-pill match">' + esc(isSolo() ? t('listPill') : t('matchPill')) + '</span>';
    if (entry.Saved) pills += '<span class="sn-pill saved">' + esc(t('savedPill')) + '</span>';
    var fan = !isSolo() && entry.SuperFrom && entry.SuperFrom[0];
    if (fan) pills += '<span class="sn-pill gold">' + esc(t('superPill', { name: fan.Name })) + '</span>';
    return '<div class="sn-title-row"><strong>' + esc(c.Title) + '</strong><span class="sn-scores">' +
        critic(c) + (c.Rating ? '<span class="sn-rating">★ ' + esc(c.Rating.toFixed(1)) + '</span>' : '') + '</span></div>' +
      '<span class="sn-meta">' + esc(meta(c)) + '</span>' +
      (pills ? '<div class="sn-tags">' + pills + '</div>' : '') +
      (c.Overview ? '<p class="sn-overview' + (fan && fan.Message ? ' one' : '') + '">' + esc(c.Overview) + '</p>' : '') +
      (fan && fan.Message ? '<div class="sn-quote">' + avatar(fan, 1) + '<span>' + quote(fan.Message) + '</span></div>' : '') +
      '<button class="sn-details-btn" data-a="details">' + I.info + esc(t('details')) + '</button>';
  }

  // Every card is built complete, so the one behind can become the top card
  // without being rebuilt (no new images, no flicker).
  function cardHtml(entry, top) {
    var c = entry.Card;
    return '<div class="sn-card ' + (top ? 'top' : 'next') + '" data-id="' + esc(c.Id) + '" data-a="details"' + (top ? '' : ' inert aria-hidden="true"') + '>' +
      '<div class="sn-poster">' + poster(c.Id, 'sn-bg', BLUR_H, true) + poster(c.Id, 'sn-fg', POSTER_H, true) +
      '<div class="sn-poster-title" aria-hidden="true">' + esc(c.Title) + '</div>' +
      '<span class="sn-stamp like">' + esc(t('likeStamp')) + '</span><span class="sn-stamp nope">' + esc(t('nopeStamp')) + '</span>' +
      '</div><div class="sn-card-body">' + bodyHtml(entry) + '</div></div>';
  }

  function deckPosition() {
    var i = currentIndex();
    var top = i >= 0 ? S.deck[i] : null;
    var next = top ? S.deck.slice(i + 1).filter(function (d) { return !d.MyVote; })[0] : null;
    return { i: i, top: top, next: next };
  }

  function endHtml() {
    var anyMatch = (S.session.Matches || []).length > 0;
    var more = '<button class="' + (anyMatch || !isSolo() ? 'sn-secondary' : 'sn-primary') + '" data-a="more"' + (S.busy ? ' disabled' : '') + '>' + esc(S.busy ? t('loading') : t('moreCards')) + '</button>';
    var text = anyMatch ? (isSolo() ? t('deckDoneSolo') : t('deckDoneGroup')) : (isSolo() ? t('soloEndMore') : t('noMatchEnd'));
    return '<div class="sn-end"><h2>' + esc(t('deckDone')) + '</h2><p class="sn-help">' + esc(text) + '</p>' +
      (anyMatch ? '<button class="sn-primary" data-a="toList">' + esc(isSolo() ? t('seeList') : t('seeMatches')) + '</button>' : '') +
      (anyMatch && !GUEST ? '<button class="sn-secondary" data-a="collOpen">' + esc(t('collSave')) + '</button>' : '') +
      (!isSolo() ? '<button class="' + (anyMatch ? 'sn-secondary' : 'sn-primary') + '" data-a="near">' + esc(t('seeNear')) + '</button>' : '') +
      more +
      '<button class="sn-secondary" style="border:0" data-a="' + (amHost() || isSolo() ? 'askEnd' : 'endSession') + '">' + esc(amHost() || isSolo() ? t('endForAll') : t('leaveSession')) + '</button></div>';
  }

  function actionsHtml(entry) {
    var s = S.session;
    var done = S.deck.length - S.deck.filter(function (d) { return !d.MyVote; }).length;
    var progress = t('progress', { i: Math.min(done + 1, S.deck.length), n: S.deck.length }) +
      ' · ' + (isSolo() ? t('addToList') : t('undoLeft', { n: s.UndoLeft || 0 }));
    var saved = entry && entry.Saved;
    var h = '<div class="sn-actions"><span class="sn-progress">' + esc(progress) + '</span><div class="sn-buttons">' +
      '<button class="sn-round s undo" data-a="undo" aria-label="' + esc(t('undo')) + '"' + (s.UndoLeft ? '' : ' disabled') + '>' + I.undo + '<span class="sn-badge">' + (s.UndoLeft || 0) + '</span></button>' +
      '<button class="sn-round l" data-a="nope" aria-label="' + esc(t('nope')) + '"' + (entry ? '' : ' disabled') + '>' + I.x + '</button>';
    if (superEnabled()) {
      h += '<button class="sn-round super" data-a="super" aria-label="' + esc(t('superLike')) + '"' + (entry && s.SuperLikesLeft > 0 ? '' : ' disabled') + '>' + I.star + '<span class="sn-badge">' + (s.SuperLikesLeft || 0) + '</span></button>';
    }
    h += '<button class="sn-round l like" data-a="like" aria-label="' + esc(t('like')) + '"' + (entry ? '' : ' disabled') + '>' + I.heart + '</button>' +
      '<button class="sn-round s save" data-a="save" aria-pressed="' + !!saved + '" aria-label="' + esc(t(saved ? 'unsave' : 'save', { list: listName() })) + '"' + (entry ? '' : ' disabled') + '>' + I.bookmark(saved) + '</button>' +
      '</div><span class="sn-hint">' + esc(superEnabled() ? t('hintSuper') : t('hint')) + '</span></div>';
    return h;
  }

  function viewSwipe() {
    var pos = deckPosition();
    var h = swipeHeader() + '<div class="sn-stack">';
    if (pos.next) h += cardHtml(pos.next, false);
    if (pos.top) h += cardHtml(pos.top, true);
    else h += endHtml();
    return h + '</div>' + actionsHtml(pos.top);
  }

  // Updates the swipe screen in place: the card behind slides forward, only one new card is built.
  function updateSwipe() {
    var stack = S.root && S.root.querySelector('.sn-stack');
    if (!stack) { render(true); return; }
    refreshHeader();
    var pos = deckPosition();
    var topId = pos.top && pos.top.Card.Id, nextId = pos.next && pos.next.Card.Id;
    Array.prototype.slice.call(stack.children).forEach(function (el) {
      if (el.classList.contains('flying')) return;
      var id = el.getAttribute('data-id');
      if (!id || (id !== topId && id !== nextId)) el.remove();
    });
    if (!pos.top) {
      if (!stack.querySelector('.sn-end')) stack.insertAdjacentHTML('beforeend', endHtml());
    } else {
      var nextEl = nextId && stack.querySelector('.sn-card[data-id="' + nextId + '"]:not(.flying)');
      if (nextEl && nextEl.classList.contains('top')) {
        nextEl.classList.remove('top', 'anim'); nextEl.classList.add('next');
        nextEl.style.transform = ''; nextEl.setAttribute('inert', ''); nextEl.setAttribute('aria-hidden', 'true');
        resetStamps(nextEl);
      }
      var topEl = stack.querySelector('.sn-card[data-id="' + topId + '"]:not(.flying)');
      if (!topEl) {
        stack.insertAdjacentHTML('beforeend', cardHtml(pos.top, true));
        topEl = stack.lastElementChild;
      } else if (topEl.classList.contains('next')) {
        topEl.classList.add('anim');
        topEl.classList.remove('next'); topEl.classList.add('top');
        topEl.removeAttribute('inert'); topEl.removeAttribute('aria-hidden');
      }
      topEl.querySelector('.sn-card-body').innerHTML = bodyHtml(pos.top);
      if (pos.next && !stack.querySelector('.sn-card[data-id="' + nextId + '"]')) {
        stack.insertAdjacentHTML('afterbegin', cardHtml(pos.next, false));
      }
      bindDrag(topEl);
    }
    var actions = S.root.querySelector('.sn-actions');
    if (actions) actions.outerHTML = actionsHtml(pos.top);
    renderLayer();
    preload(pos.i);
  }

  function preload(from) {
    var n = 0;
    for (var k = Math.max(0, from) + 2; k < S.deck.length && n < 3; k++) {
      if (S.deck[k].MyVote) continue;
      n++;
      var id = S.deck[k].Card.Id;
      if (preload.done[id]) continue;
      preload.done[id] = true;
      new Image().src = imageUrl(id, POSTER_H);
      new Image().src = imageUrl(id, BLUR_H);
    }
  }
  preload.done = {};


  function nearRow(n) {
    var c = n.Card;
    var row = '<div class="sn-near-row"><button class="sn-item" data-a="openNear" data-v="' + esc(c.Id) + '"><span class="sn-thumb">' + poster(c.Id) + '</span>' +
      '<span class="sn-item-text"><strong>' + esc(c.Title) + '</strong>' +
      '<span class="sn-meta" style="color:var(--sn-accent-text)">' + esc(t('likedBy', { names: n.LikedBy.join(', ') })) + '</span>' +
      (n.SuperBy.length ? '<span class="sn-meta" style="color:var(--sn-gold)">' + esc(t('superBy', { names: n.SuperBy.join(', ') })) + '</span>' : '') +
      ((n.Missing || []).length ? '<span class="sn-meta">' + esc(t('missing', { names: n.Missing.join(', ') })) + '</span>' : '') +
      '</span>' +
      '<span class="sn-badge" style="position:static;min-width:44px;height:26px;font-size:12px;background:#241F47;color:var(--sn-text);border:1px solid var(--sn-accent)">' + esc(t('ofPeople', { n: n.LikedBy.length, of: n.Of })) + '</span></button>';
    if (!n.Mine) row += '<button class="sn-metoo" data-a="nearLike" data-v="' + esc(c.Id) + '">' + esc(t('meToo')) + '</button>';
    return row + '</div>';
  }
  function viewNear() {
    var items = S.near || [];
    var mine = items.filter(function (n) { return n.Mine; });
    var theirs = items.filter(function (n) { return !n.Mine; });
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="toSwipe" aria-label="' + esc(t('back')) + '">' + I.back + '</button>' +
      '<div class="sn-top-text"><h1>' + esc(t('nearTitle')) + '</h1><p>' + esc(filtersText()) + '</p></div></div>';
    h += '<div class="sn-scroll"><p class="sn-help">' + esc(S.near === null ? t('loading') : (items.length ? t('nearIntro') : t('nearEmpty'))) + '</p>';
    if (S.near !== null && items.length) {
      h += '<h3 class="sn-near-head">' + esc(t('nearMine')) + ' <span>' + mine.length + '</span></h3>' +
        '<p class="sn-meta">' + esc(mine.length ? t('nearMineHelp') : t('nearMineEmpty')) + '</p><div class="sn-list">' + mine.map(nearRow).join('') + '</div>';
      h += '<h3 class="sn-near-head">' + esc(t('nearOthers')) + ' <span>' + theirs.length + '</span></h3>' +
        '<p class="sn-meta">' + esc(theirs.length ? t('nearOthersHelp') : t('nearOthersEmpty')) + '</p><div class="sn-list">' + theirs.map(nearRow).join('') + '</div>';
    }
    h += '</div><div class="sn-bottom"><button class="sn-primary" data-a="more">' + esc(t('moreCards')) + '</button>' +
      '<button class="sn-secondary" data-a="toSwipe">' + esc(t('backToSwipe')) + '</button></div>';
    return h;
  }

  // The matches of the evenings that are over, for who was there.
  function viewPast() {
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="pastBack" aria-label="' + esc(t('back')) + '">' + I.back + '</button>' +
      '<div class="sn-top-text"><h1>' + esc(t('pastTitle')) + '</h1></div></div><div class="sn-scroll">' +
      '<p class="sn-help">' + esc((S.past || []).length ? t('pastHelp') : t('pastEmpty')) + '</p>';
    (S.past || []).forEach(function (e) {
      var d = new Date(e.At), o = { weekday: 'long', day: 'numeric', month: 'long' };
      if (d.getFullYear() !== new Date().getFullYear()) o.year = 'numeric';
      h += '<div class="sn-box"><div class="sn-open-row" style="border:0;padding:0"><span class="sn-open-text"><strong>' + esc(d.toLocaleDateString(S.lang === 'it' ? 'it-IT' : 'en-GB', o)) + '</strong>' +
        '<span class="sn-meta">' + esc((e.Names || []).join(', ')) + '</span></span>' +
        '<button class="sn-secondary sn-open-btn sn-open-close" data-a="pastForget" data-v="' + esc(e.Id) + '" title="' + esc(t('pastForget')) + '" aria-label="' + esc(t('pastForget')) + '">' + I.close + '</button></div><div class="sn-list">' +
        (e.Titles || []).map(function (x) {
          var bits = [x.Year, x.Watched ? t('pastSeen') : ''].filter(Boolean).join(' · ');
          return '<button class="sn-item" data-a="pastOpen" data-v="' + esc(x.Id) + '"><span class="sn-thumb">' + poster(x.Id, '', 240) + '</span>' +
            '<span class="sn-item-text"><strong>' + esc(x.Title) + '</strong><span class="sn-meta">' + esc(bits) + '</span></span></button>';
        }).join('') + '</div></div>';
    });
    return h + '</div>';
  }

  function viewList() {
    var ids = S.session.Matches || [];
    var items = ids.map(entryById).filter(Boolean);
    var h = '<div class="sn-top"><button class="sn-icon-btn" data-a="toSwipe" aria-label="' + esc(t('back')) + '">' + I.back + '</button>' +
      '<div class="sn-top-text"><h1>' + esc(isSolo() ? t('yourList') : t('yourMatches')) + '</h1><p>' + esc(filtersText()) + '</p></div></div>';
    h += '<div class="sn-scroll"><p class="sn-help">' + esc(items.length ? (isSolo() ? t('listIntro') : t('matchesIntro')) : t('listEmpty')) + '</p><div class="sn-list">';
    items.forEach(function (e) {
      var c = e.Card;
      h += '<button class="sn-item" data-a="openMatch" data-v="' + esc(c.Id) + '"><span class="sn-thumb">' + poster(c.Id) + '</span>' +
        '<span class="sn-item-text"><strong>' + esc(c.Title) + '</strong><span class="sn-meta">' + esc(meta(c)) + '</span></span>' +
        (c.Rating ? '<span class="sn-rating">★ ' + esc(c.Rating.toFixed(1)) + '</span>' : '') + '</button>';
    });
    h += '</div></div><div class="sn-bottom">';
    if (items.length) h += '<button class="sn-primary" data-a="pick">' + esc(t('pickForMe')) + '</button>';
    if (items.length >= 2 && !isSolo()) h += '<button class="sn-secondary" data-a="tourOpen">' + esc(t('tourBtn')) + '</button>' +
      '<button class="sn-secondary" data-a="wheelOpen">' + esc(t('wheelBtn')) + '</button>';
    if (items.length && !GUEST) h += '<button class="sn-secondary" data-a="collOpen">' + esc(t('collSave')) + '</button>';
    h += '<button class="sn-secondary" data-a="toSwipe">' + esc(t('backToSwipe')) + '</button>' +
      '<button class="sn-secondary" data-a="' + (amHost() || isSolo() ? 'askEnd' : 'endSession') + '">' + esc(amHost() || isSolo() ? t('endForAll') : t('leaveSession')) + '</button></div>';
    return h;
  }

  function layerHtml() {
    var L = S.layer;
    if (!L) return '';
    var c = L.entry && L.entry.Card;
    if (L.type === 'details') {
      var e = L.entry;
      var facts = [
        [t('director'), (c.Directors || []).join(', ')],
        [t('runtime'), runtime(c.RuntimeMinutes)],
        [t('audio'), (c.AudioLanguages || []).map(langName).join(', ')],
        [t('subtitles'), (c.SubtitleLanguages || []).map(langName).join(', ')]
      ].filter(function (x) { return x[1]; });
      return '<div class="sn-layer" data-a="closeLayer"><div class="sn-sheet" data-stop>' +
        '<div class="sn-grabber" aria-hidden="true"></div>' +
        '<div class="sn-row" style="align-items:flex-start"><span class="sn-thumb" style="width:76px;height:108px;border-radius:12px">' + poster(c.Id) + '</span>' +
        '<div style="flex:1;min-width:0;display:flex;flex-direction:column;gap:6px"><h2 style="font-size:22px;line-height:1.15">' + esc(c.Title) + '</h2>' +
        '<span class="sn-meta">' + esc(meta(c)) + '</span><div class="sn-chips">' +
        (c.Rating ? '<span class="sn-pill gold">★ ' + esc(c.Rating.toFixed(1)) + '</span>' : '') +
        critic(c, true) +
        (c.Quality ? '<span class="sn-pill">' + esc(c.Quality) + '</span>' : '') +
        (c.OfficialRating ? '<span class="sn-pill">' + esc(c.OfficialRating) + '</span>' : '') + '</div></div>' +
        '<button class="sn-icon-btn" data-a="closeLayer" aria-label="' + esc(t('close')) + '" data-autofocus>' + I.close + '</button></div>' +
        (c.Tagline ? '<p style="font-style:italic;color:var(--sn-accent-text)">' + esc(c.Tagline) + '</p>' : '') +
        (c.Overview ? '<div class="sn-field"><h3 class="sn-label">' + esc(t('plot')) + '</h3><p style="line-height:1.5">' + esc(c.Overview) + '</p></div>' : '') +
        (facts.length ? '<div class="sn-facts">' + facts.map(function (x) { return '<div><span>' + esc(x[0]) + '</span><b>' + esc(x[1]) + '</b></div>'; }).join('') + '</div>' : '') +
        ((c.Cast || []).length ? '<div class="sn-field"><h3 class="sn-label">' + esc(t('cast')) + '</h3><p>' + esc(c.Cast.join(', ')) + '</p></div>' : '') +
        (e.MyVote ? '' : '<div class="sn-seg"><button data-a="nope">' + esc(t('nope')) + '</button><button style="background:var(--sn-accent);border:0;color:#fff" data-a="like">' + esc(t('like')) + '</button></div>') +
        '<button class="sn-secondary" data-a="save">' + I.bookmark(e.Saved) + esc(t(e.Saved ? 'unsave' : 'save', { list: listName() })) + '</button>' +
        '</div></div>';
    }
    if (L.type === 'menu') {
      var opt = function (action, title, help) {
        return '<button class="sn-item" data-a="' + action + '"><span class="sn-item-text"><strong>' + esc(title) + '</strong>' +
          (help ? '<span class="sn-meta">' + esc(help) + '</span>' : '') + '</span></button>';
      };
      return '<div class="sn-layer" data-a="closeLayer"><div class="sn-sheet" data-stop><div class="sn-grabber" aria-hidden="true"></div>' +
        '<h2 style="font-size:21px">' + esc(t('menu')) + '</h2><div class="sn-list">' +
        (GUEST ? '' : opt('restartDeck', t('restartDeck'), isSolo() ? t('restartDeckHelpSolo') : t('restartDeckHelp'))) +
        (isSolo() || GUEST ? '' : opt('showLobby', t('showCode'), S.session.Code)) +
        (amHost() || isSolo() ? opt('askEnd', t('endForAll'), t('endForAllHelp')) : opt('endSession', t('leaveSession'), GUEST ? t('guestLeaveHelp') : t('leaveHelp'))) +
        '</div><button class="sn-secondary" style="border:0" data-a="closeLayer" data-autofocus>' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'scanHow') {
      return '<div class="sn-layer center"><div class="sn-dialog" role="dialog" style="background:#171A25;border:1px solid var(--sn-line)">' +
        '<span style="color:var(--sn-accent-text)">' + I.camera + '</span>' +
        '<h2 class="sn-big" style="font-size:22px">' + esc(t('scanHowTitle')) + '</h2>' +
        '<p class="sn-help">' + esc(t('scanHowText')) + '</p>' +
        '<p class="sn-meta">' + esc(t('scanHowTip')) + '</p>' +
        '<button class="sn-primary" data-a="scanPhoto" data-autofocus>' + esc(t('takePhoto')) + '</button>' +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'scan') {
      return '<div class="sn-layer center" style="background:#000;gap:16px;justify-content:center">' +
        '<h2 style="font-size:20px">' + esc(t('scanTitle')) + '</h2>' +
        '<div style="position:relative;width:min(78vw,340px);aspect-ratio:1;border-radius:20px;overflow:hidden;background:#111">' +
        '<video class="sn-scan-video" playsinline muted autoplay style="width:100%;height:100%;object-fit:cover"></video>' +
        '<div aria-hidden="true" style="position:absolute;inset:14%;border:3px solid rgba(255,255,255,.85);border-radius:16px"></div></div>' +
        '<p class="sn-help" style="max-width:320px;text-align:center">' + esc(t('scanText')) + '</p>' +
        '<button class="sn-secondary" style="max-width:320px" data-a="scanPhoto">' + I.camera + esc(t('usePhoto')) + '</button>' +
        '<button class="sn-secondary" style="max-width:320px;border:0" data-a="closeLayer" data-autofocus>' + esc(t('cancel')) + '</button></div>';
    }
    if (L.type === 'confirmEnd') {
      return '<div class="sn-layer center"><div class="sn-dialog" role="alertdialog" style="background:#171A25;border:1px solid var(--sn-line)">' +
        '<h2 class="sn-big" style="font-size:24px">' + esc(t('endConfirmTitle')) + '</h2>' +
        '<p class="sn-help">' + esc(isSolo() ? t('endSoloText') : t('endConfirmText', { code: S.session.Code })) + '</p>' +
        '<button class="sn-primary" style="background:#C2475A" data-a="endSession">' + esc(t('endConfirmOk')) + '</button>' +
        '<button class="sn-secondary" data-a="closeLayer" data-autofocus>' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'super') {
      return '<div class="sn-layer" data-a="closeLayer"><div class="sn-sheet gold" data-stop>' +
        '<div class="sn-row"><span style="color:var(--sn-gold)">' + I.star + '</span><h2 style="font-size:21px">' + esc(t('superTitle', { title: c.Title })) + '</h2></div>' +
        '<p class="sn-help">' + esc(t('superText')) + '</p>' +
        (L.provos || []).map(function (p, i) { return '<button class="sn-provo" data-a="sendSuper" data-v="' + i + '"' + (i === 0 ? ' data-autofocus' : '') + '>' + quote(p) + '</button>'; }).join('') +
        '<div class="sn-row" style="gap:8px"><button class="sn-secondary" style="flex:1" data-a="provoMore">' + esc(t('provoMore')) + '</button>' +
        '<button class="sn-secondary" style="flex:1" data-a="sendSuper" data-v="rnd">' + esc(t('provoRandom')) + '</button></div>' +
        '<button class="sn-secondary" data-a="sendSuper" data-v="-1">' + esc(t('sendNoMessage')) + '</button>' +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'confirmNope') {
      var fan = L.entry.SuperFrom[0];
      return '<div class="sn-layer center"><div class="sn-dialog gold" role="alertdialog">' +
        avatar(fan, 1, 56) +
        '<h2 class="sn-big" style="font-size:26px">' + esc(t('stopTitle')) + '</h2>' +
        '<p class="sn-help">' + esc(t('stopText', { name: fan.Name, title: c.Title })) + '</p>' +
        (fan.Message ? '<p style="font-style:italic;color:#F5DFA8">' + quote(fan.Message) + '</p>' : '') +
        '<button class="sn-primary" data-a="like" data-autofocus>' + esc(t('convinced')) + '</button>' +
        '<button class="sn-secondary" data-a="forceNope">' + esc(t('passAnyway')) + '</button></div></div>';
    }
    if (L.type === 'match') {
      var solo = !L.near && (isSolo() || L.picked);
      var people = others().length + 1;
      return '<div class="sn-layer full">' + (L.near || L.seen ? '' : confetti()) +
        '<span class="sn-kicker">' + esc(L.tourney ? t('tourChampion') : L.wheel ? t('wheelDecided') : (L.near ? t('nearTitle').toUpperCase() : (solo ? t('tonight') : t('itsMatch')))) + '</span>' +
        '<h2 class="sn-big">' + esc(L.near ? t('likedBy', { names: L.near.LikedBy.join(', ') }) : (solo ? t('pickedForYou') : (people > 2 ? t('likedByAll') : t('likedByBoth')))) + '</h2>' +
        '<div class="sn-match-poster">' + poster(c.Id) + '</div>' +
        '<strong style="font-size:18px">' + esc(c.Title) + '</strong><span class="sn-meta">' + esc(meta(c)) + '</span>' +
        '<div style="width:100%;display:flex;flex-direction:column;gap:10px;margin-top:auto">' +
        (GUEST ? '<p class="sn-help" style="text-align:center">' + esc(t('guestNoPlay')) + '</p>' :
        '<button class="sn-primary" data-a="devices" data-autofocus>' + I.tv + esc(t('playOn')) + '</button>') +
        (L.near && !L.near.Mine ? '<button class="sn-secondary" style="border-color:var(--sn-accent);color:var(--sn-accent-text)" data-a="nearLike" data-v="' + esc(c.Id) + '">' + esc(t('meToo')) + '</button>' : '') +
        (GUEST ? '' : '<button class="sn-secondary" data-a="watchHere">' + esc(t('watchHere')) + '</button>') +
        (GUEST || isSolo() ? '' : '<button class="sn-secondary" style="border-color:var(--sn-teal);color:var(--sn-teal)" data-a="' + (isIosApp() ? 'iosSync' : 'syncStart') + '" data-v="' + esc(c.Id) + '">' + I.group + esc(t('syncBtn')) + '</button>') +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(S.view === 'list' || S.view === 'near' ? t('backToList') : t('keepSwiping')) + '</button>' +
        '</div></div>';
    }
    if (L.type === 'devices') {
      var body;
      if (L.list === null) body = '<p class="sn-help">' + esc(t('loading')) + '</p>';
      else if (!L.list.length) body = '<p class="sn-help">' + esc(t('noDevices')) + '</p><button class="sn-secondary" data-a="devices">' + esc(t('retry')) + '</button>';
      else body = L.list.map(function (d) {
        return '<button class="sn-item" data-a="playOn" data-v="' + esc(d.SessionId) + '" data-n="' + esc(d.Name) + '">' + I.tv +
          '<span class="sn-item-text"><strong>' + esc(d.Name) + '</strong><span class="sn-meta">' + esc(d.Client) + '</span></span></button>';
      }).join('');
      return '<div class="sn-layer" data-a="closeLayer"><div class="sn-sheet" data-stop><div class="sn-grabber" aria-hidden="true"></div>' +
        '<h2 style="font-size:21px">' + esc(t('devicesTitle')) + '</h2><span class="sn-meta">' + esc(c.Title) + '</span>' +
        '<div class="sn-list">' + body + '</div>' +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer" data-autofocus>' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'alldone') {
      var canWheel = (S.session.Matches || []).length >= 2;
      return '<div class="sn-layer center"><div class="sn-dialog" role="alertdialog" style="background:#171A25;border:1px solid var(--sn-accent)">' +
        '' +
        '<h2 class="sn-big" style="font-size:24px">' + esc(t('allDoneTitle')) + '</h2>' +
        '<p class="sn-help">' + esc(L.n ? t('allDoneText', { name: L.from, n: L.n }) : t('allDoneNone')) + '</p>' +
        (canWheel ? '<button class="sn-primary" data-a="tourOpen" data-autofocus>' + esc(t('tourBtn')) + '</button>' +
          '<button class="sn-secondary" data-a="wheelOpen">' + esc(t('wheelBtn')) + '</button>' : '') +
        ((S.session.Matches || []).length ? '<button class="sn-' + (canWheel ? 'secondary' : 'primary') + '" data-a="toList">' + esc(t('seeAllMatches')) + '</button>'
          : '<button class="sn-primary" data-a="near">' + esc(t('seeNear')) + '</button>') +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('keepSwiping2')) + '</button></div></div>';
    }
    if (L.type === 'tourney') {
      var tr = S.session && S.session.Tourney;
      if (!tr || !tr.Left || !tr.Right) return '';
      var meT = me(), canNext = tr.Voted.length > 0 && (amHost() || (meT && meT.Name === tr.StartedBy));
      return '<div class="sn-layer full sn-tour-layer"><span class="sn-kicker">' + esc(tourRoundName(tr.InRound)) + '</span>' +
        (tr.Last ? '<p class="sn-meta" style="color:var(--sn-teal)">' + esc(tourResultText(tr.Last)) + '</p>' : '<p class="sn-help" style="text-align:center">' + esc(t('tourHelp')) + '</p>' +
          (tr.OfMatches > tr.Entered ? '<p class="sn-meta" style="text-align:center">' + esc(t('tourCut', { n: tr.Entered, of: tr.OfMatches })) + '</p>' : '')) +
        tourDuelHtml(tr, true) +
        '<div style="width:100%;display:flex;flex-direction:column;gap:10px;margin-top:auto">' +
        '<p class="sn-meta" style="text-align:center">' + esc((tr.MyVote >= 0 ? t('tourVoted', { names: tr.Waiting.join(', ') || '…' }) : t('tourWaiting', { names: tr.Waiting.join(', ') || '…' }))) + '</p>' +
        (canNext ? '<button class="sn-secondary" data-a="tourNext">' + esc(t('tourNext')) + '</button>' : '') +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'wheel') {
      var w = S.session && S.session.Wheel;
      if (!w) return '';
      var mine = me(), pushed = mine && w.Pushes && Object.prototype.hasOwnProperty.call(w.Pushes, mine.Name);
      var canSpin = w.Winner < 0 && Object.keys(w.Pushes || {}).length > 0 && (amHost() || (mine && mine.Name === w.StartedBy));
      var hw = '<div class="sn-layer full sn-wheel-layer"><span class="sn-kicker">' + esc(w.Winner >= 0 ? t('wheelSpinning') : t('wheelTitle').toUpperCase()) + '</span>' +
        wheelSvg(w, 300) +
        '<div style="width:100%;display:flex;flex-direction:column;gap:10px;margin-top:auto">';
      if (w.Winner < 0) {
        hw += '<p class="sn-help" style="text-align:center">' + esc(t('wheelHelp')) + '</p>';
        if (!pushed) {
          hw += '<div class="sn-power"><span class="sn-power-fill"></span></div>' +
            '<button class="sn-primary sn-hold" data-hold="wheel">' + esc(t('wheelHold')) + '</button>';
        } else {
          hw += '<p class="sn-meta" style="text-align:center">' + esc(t('wheelPushed', { names: (w.Waiting || []).join(', ') || '…' })) + '</p>';
        }
        if (!pushed && (w.Waiting || []).length > 1) hw += '<p class="sn-meta" style="text-align:center">' + esc(t('wheelWaiting', { names: w.Waiting.join(', ') })) + '</p>';
        if (canSpin) hw += '<button class="sn-secondary" data-a="wheelSpin">' + esc(t('wheelSpinNow')) + '</button>';
        hw += '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('cancel')) + '</button>';
      }
      return hw + '</div></div>';
    }
    if (L.type === 'matches') {
      var hm = '<div class="sn-layer full">' + confetti() +
        '<span class="sn-kicker">' + esc(t('itsMatch')) + '</span>' +
        '<h2 class="sn-big">' + esc(t('manyMatches', { n: L.entries.length })) + '</h2>' +
        '<p class="sn-help" style="text-align:center">' + esc(t('manyMatchesText')) + '</p><div class="sn-many">';
      L.entries.forEach(function (e) {
        hm += '<button class="sn-many-item" data-a="openMatch" data-v="' + esc(e.Card.Id) + '"><span class="sn-thumb">' + poster(e.Card.Id) + '</span><span>' + esc(e.Card.Title) + '</span></button>';
      });
      return hm + '</div><div style="width:100%;display:flex;flex-direction:column;gap:10px;margin-top:auto">' +
        '<button class="sn-primary" data-a="toList" data-autofocus>' + esc(t('seeAllMatches')) + '</button>' +
        '<button class="sn-secondary" data-a="closeLayer">' + esc(t('keepSwiping2')) + '</button></div></div>';
    }
    if (L.type === 'iosSync') {
      return '<div class="sn-layer center"><div class="sn-dialog" role="dialog" style="background:#0F2622;border:1px solid var(--sn-teal)">' +
        '<span style="color:var(--sn-teal)">' + I.group + '</span>' +
        '<h2 class="sn-big" style="font-size:22px">' + esc(t('iosSyncTitle')) + '</h2>' +
        '<p class="sn-help">' + esc(t('iosSyncText')) + '</p>' +
        '<p class="sn-meta" style="word-break:break-all">' + esc(webAddress()) + '</p>' +
        '<button class="sn-primary" style="background:#2E8F7E" data-a="iosSyncOpen" data-autofocus>' + esc(t('iosSyncOpen')) + '</button>' +
        '<button class="sn-secondary" data-a="iosSyncCopy">' + esc(t('iosSyncCopy')) + '</button>' +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'syncHost') {
      return '<div class="sn-layer center"><div class="sn-dialog" role="dialog" style="background:#0F2622;border:1px solid var(--sn-teal)">' +
        '<span style="color:var(--sn-teal)">' + I.group + '</span>' +
        '<h2 class="sn-big" style="font-size:22px">' + esc(t('syncHostTitle', { title: L.title || '' })) + '</h2>' +
        '<p class="sn-help">' + esc(t('syncHostText')) + '</p>' +
        '<p class="sn-meta">' + esc(t('syncIn')) + ': ' + esc((L.people || []).join(', ') || '…') + '</p>' +
        '<button class="sn-primary" style="background:#2E8F7E" data-a="syncGo" data-autofocus' + (L.busy ? ' disabled' : '') + '>' + esc(t('syncStartAll')) + '</button>' +
        '<button class="sn-secondary" style="border:0" data-a="syncCancel">' + esc(t('syncCancel')) + '</button></div></div>';
    }
    if (L.type === 'syncInvite') {
      return '<div class="sn-layer center"><div class="sn-dialog" role="alertdialog" style="background:#0F2622;border:1px solid var(--sn-teal)">' +
        '' +
        '<h2 class="sn-big" style="font-size:22px">' + esc(t('syncInviteTitle2', { name: L.from })) + '</h2>' +
        '<p class="sn-help">' + esc(t('syncInviteText', { title: L.title || '' })) + '</p>' +
        (L.count > 0 ? '<p class="sn-meta" style="color:var(--sn-teal)">' + esc(t('syncAuto', { n: L.count })) + '</p>' : '') +
        '<button class="sn-primary" style="background:#2E8F7E" data-a="syncJoin" data-autofocus>' + esc(t('syncJoin')) + '</button>' +
        '<button class="sn-secondary" data-a="closeLayer">' + esc(t('syncLater')) + '</button></div></div>';
    }
    if (L.type === 'collection') {
      var n = (S.session.Matches || []).length;
      var h2 = '<div class="sn-layer" data-a="closeLayer"><div class="sn-sheet" data-stop><div class="sn-grabber" aria-hidden="true"></div>' +
        '<h2 style="font-size:21px">' + esc(t('collTitle')) + '</h2><p class="sn-help">' + esc(t('collHelp', { n: n })) + '</p>';
      if (!L.list) return h2 + '<p class="sn-meta">' + esc(t('loading')) + '</p></div></div>';
      h2 += '<button class="sn-coll' + (L.choice === 'new' ? ' on' : '') + '" data-a="collPick" data-v="new" aria-pressed="' + (L.choice === 'new') + '">' + esc(t('collNew')) + '</button>';
      if (L.choice === 'new') {
        h2 += '<label class="sn-label" for="sn-coll-name">' + esc(t('collName')) + '</label>' +
          '<input id="sn-coll-name" class="sn-input sn-name" maxlength="80" value="' + esc(L.name) + '" data-c="collName">';
      }
      if (L.list.length) {
        h2 += '<span class="sn-label">' + esc(t('collExisting')) + '</span><div class="sn-coll-list">';
        L.list.forEach(function (col) {
          h2 += '<button class="sn-coll' + (L.choice === col.Id ? ' on' : '') + '" data-a="collPick" data-v="' + esc(col.Id) + '" aria-pressed="' + (L.choice === col.Id) + '">' + esc(col.Name) + '</button>';
        });
        h2 += '</div>';
      }
      return h2 + '<button class="sn-primary" data-a="collSave"' + (L.busy ? ' disabled' : '') + '>' + esc(L.busy ? t('loading') : t('collOk')) + '</button>' +
        '<button class="sn-secondary" style="border:0" data-a="closeLayer">' + esc(t('cancel')) + '</button></div></div>';
    }
    if (L.type === 'guestAsk') {
      return '<div class="sn-layer center"><div class="sn-dialog" role="alertdialog" style="background:#171A25;border:1px solid var(--sn-accent)">' +
        '' +
        '<h2 class="sn-big" style="font-size:24px">' + esc(t('guestAskTitle', { name: L.name })) + '</h2>' +
        '<p class="sn-help">' + esc(t('guestAskText')) + '</p>' +
        '<button class="sn-primary" data-a="guestYes" data-v="' + esc(L.id) + '" data-autofocus>' + esc(t('guestLetIn')) + '</button>' +
        '<button class="sn-secondary" data-a="guestNo" data-v="' + esc(L.id) + '">' + esc(t('guestNo')) + '</button></div></div>';
    }
    if (L.type === 'sad') {
      return '<div class="sn-layer center"><div class="sn-dialog pink" role="alertdialog">' +
        '' +
        '<span class="sn-kicker" style="color:#F0A3AE">' + esc(t('sadKicker')) + '</span>' +
        '<h2 class="sn-big" style="font-size:24px;line-height:1.15">' + esc(t('sadTitle', { name: L.from, title: L.title || '' })) + '</h2>' +
        '<p style="color:#F3D6DA;line-height:1.5">' + esc(t('sadText')) + '</p>' +
        '<button class="sn-primary" style="background:#C2475A" data-a="rethink" data-v="' + esc(L.item || '') + '" data-autofocus>' + esc(t('rethink')) + '</button>' +
        '<button class="sn-secondary" style="border-color:#5A2A33;color:#F3D6DA" data-a="closeLayer">' + esc(t('standFirm')) + '</button></div></div>';
    }
    if (L.type === 'heartbreak') {
      return '<div class="sn-layer center"><div class="sn-dialog pink" role="alertdialog">' + I.broken +
        '<span class="sn-kicker" style="color:#F0A3AE">' + esc(t('heartbreakKicker')) + '</span>' +
        '<h2 class="sn-big" style="font-size:24px;line-height:1.15">' + esc(t('heartbreakTitle', { name: L.from, title: L.title })) + '</h2>' +
        '<p style="color:#F3D6DA;line-height:1.5">' + esc(L.line) + '</p>' +
        '<button class="sn-primary" style="background:#C2475A" data-a="sad" data-autofocus>' + esc(t('sendSad')) + '</button>' +
        '<button class="sn-secondary" style="border-color:#5A2A33;color:#F3D6DA" data-a="closeLayer">' + esc(t('survive')) + '</button></div></div>';
    }
    return '';
  }

  /* ---------------------------------------------------------------- drag */
  var drag = null;
  function topCard() { return S.root && S.root.querySelector('.sn-card.top:not(.flying)'); }
  function bindDrag(card) {
    if (!card || card.getAttribute('data-bound')) return;
    card.setAttribute('data-bound', '1');
    var frame = 0;
    card.addEventListener('pointerdown', function (e) {
      if (!card.classList.contains('top') || card.classList.contains('flying') || e.target.closest('button')) return;
      drag = { card: card, x: e.clientX, dx: 0, moved: false, id: e.pointerId };
      card.classList.remove('anim');
      try { card.setPointerCapture(e.pointerId); } catch (err) { /* older browsers */ }
    });
    card.addEventListener('pointermove', function (e) {
      if (!drag || drag.card !== card || e.pointerId !== drag.id) return;
      drag.dx = e.clientX - drag.x;
      if (Math.abs(drag.dx) > 6) drag.moved = true;
      if (!frame) frame = requestAnimationFrame(function () { frame = 0; if (drag && drag.card === card) setCardOffset(card, drag.dx); });
    });
    var end = function (e) {
      if (!drag || drag.card !== card || e.pointerId !== drag.id) return;
      var dx = drag.dx, moved = drag.moved;
      drag = null;
      card.dataset.dragged = moved ? '1' : '';
      if (dx > 110) vote('like');
      else if (dx < -110) tryNope();
      else snapBack();
    };
    card.addEventListener('dragstart', function (e) { e.preventDefault(); });
    card.addEventListener('pointerup', end);
    card.addEventListener('pointercancel', end);
  }
  function setCardOffset(card, dx) {
    card.style.transform = dx ? 'translate3d(' + dx + 'px,0,0) rotate(' + (dx / 20) + 'deg)' : '';
    var like = card.querySelector('.sn-stamp.like'), nope = card.querySelector('.sn-stamp.nope');
    if (like) like.style.opacity = Math.max(0, Math.min(1, dx / 110));
    if (nope) nope.style.opacity = Math.max(0, Math.min(1, -dx / 110));
  }
  function resetStamps(card) {
    card.querySelectorAll('.sn-stamp').forEach(function (st) { st.style.opacity = 0; });
  }
  function snapBack() {
    var card = topCard();
    if (!card) return;
    card.classList.add('anim');
    setCardOffset(card, 0);
  }
  function flyOut(card, dir) {
    if (!card) return;
    card.classList.add('flying');
    card.removeAttribute('data-a');
    card.setAttribute('inert', '');
    if (REDUCE) { card.remove(); return; }
    card.classList.add('anim');
    setCardOffset(card, dir * (window.innerWidth + 200));
    setTimeout(function () { card.remove(); }, 260);
  }

  /* ---------------------------------------------------------------- events */
  function closeLayer() { stopScan(); S.layer = null; render(); setTimeout(showNext, 50); }
  function showNext() { if (!S.layer) showQueued(); }

  function onClick(e) {
    var el = e.target.closest('[data-a]');
    if (!el || !S.root.contains(el)) return;
    // Clicks inside a sheet must not close it through the backdrop.
    if (el.classList.contains('sn-layer') && e.target.closest('[data-stop]')) return;
    var a = el.getAttribute('data-a'), v = el.getAttribute('data-v');
    if (GUEST && !GUEST_ALLOWED[a]) return;
    var i = currentIndex(), entry = i >= 0 ? S.deck[i] : null;
    var about = S.layer && /^(details|confirmNope|super)$/.test(S.layer.type) && S.layer.entry ? S.layer.entry.Card.Id : null;
    switch (a) {
      case 'close': close(); break;
      case 'mode': S.form.mode = v; render(); break;
      case 'type': S.form.itemType = v; S.form.genres = []; render(); loadGenres(); break;
      case 'genre':
        if (!v) S.form.genres = [];
        else {
          var at = S.form.genres.indexOf(v);
          if (at >= 0) S.form.genres.splice(at, 1); else S.form.genres.push(v);
        }
        render(); break;
      case 'runtime': S.form.maxRuntime = parseInt(v, 10) || 0; render(); break;
      case 'create': createSession(); break;
      case 'join': joinSession(v, true); break;
      case 'joinTyped': joinSession(S.form.code, false); break;
      case 'joinOpen': joinSession(v, false); break;
      case 'wheelOpen':
        if ((S.session.Matches || []).length < 2) { showToast(t('wheelNeed2')); break; }
        S.layer = null;
        api('Sessions/' + S.session.Code + '/Wheel', 'POST').then(function (w) { S.session.Wheel = w; wheelShow(); })
          .catch(function () { showToast(t('wheelNeed2')); });
        break;
      case 'tourOpen':
        if ((S.session.Matches || []).length < 2) { showToast(t('tourNeed2')); break; }
        // A tournament with more than 16 would take ages: the wheel decides instead.
        if ((S.session.Matches || []).length > 16) {
          showToast(t('tourToWheel'));
          S.layer = null;
          api('Sessions/' + S.session.Code + '/Wheel', 'POST').then(function (w) { S.session.Wheel = w; wheelShow(); })
            .catch(function () { showToast(t('wheelNeed2')); });
          break;
        }
        S.layer = null;
        api('Sessions/' + S.session.Code + '/Tourney', 'POST').then(function (tr) { S.session.Tourney = tr; tourShow(); })
          .catch(function () { showToast(t('tourNeed2')); });
        break;
      case 'tourVote': {
        var trv = S.session && S.session.Tourney;
        if (!trv || trv.MyVote >= 0) break;
        trv.MyVote = parseInt(v, 10); render();
        api('Sessions/' + S.session.Code + '/Tourney/Vote', 'POST', { Id: trv.Id, Duel: trv.Duel, Side: trv.MyVote })
          .then(function (r) { if (r) S.session.Tourney = r; tourShow(); })
          .catch(function () { pollOnce(); });
        break;
      }
      case 'tourNext':
        api('Sessions/' + S.session.Code + '/Tourney/Next', 'POST').then(function (r) { if (r) S.session.Tourney = r; tourShow(); }).catch(function () {});
        break;
      case 'wheelSpin':
        api('Sessions/' + S.session.Code + '/Wheel/Spin', 'POST').then(function (w) { S.session.Wheel = w; wheelShow(); }).catch(function () {});
        break;
      case 'past': S.view = 'past'; render(); break;
      case 'pastBack': S.view = 'start'; render(); break;
      case 'pastOpen': openItem(v); S.view = 'start'; break;
      case 'pastForget':
        api('Evenings/' + v, 'DELETE').then(function () {
          S.past = (S.past || []).filter(function (e) { return e.Id !== v; });
          showToast(t('pastForgotten'));
          render();
        }).catch(function (e) { showToast(errorText(e)); });
        break;
      case 'boardOpen': boardStart(v); break;
      case 'boardClose': boardStop(); S.view = 'start'; render(); loadOpen(); break;
      case 'closeOpen':
      case 'closeAllOpen': {
        var codes = a === 'closeOpen' ? [v] : (S.open || []).filter(function (o) { return o.CanClose; }).map(function (o) { return o.Code; });
        Promise.all(codes.map(function (code) {
          return api('Sessions/' + code + '/Close', 'POST').then(function () { return 1; }, function () { return 0; });
        })).then(function (done) {
          var n = done.reduce(function (x, y) { return x + y; }, 0);
          if (codes.indexOf(S.form.resume) >= 0) { S.form.resume = null; setKey('localStorage', 'pm-last', null); }
          showToast(n > 1 ? t('openClosedN', { n: n }) : t('openClosed'));
          loadOpen();
        });
        break;
      }
      case 'share': shareLink(); break;
      case 'toSwipe': S.view = 'swipe'; S.layer = null; render(); break;
      case 'toList':
        S.view = 'list'; S.layer = null; render();
        if (S.session && !isSolo()) api('Sessions/' + S.session.Code + '/Looking', 'POST').catch(function () {});
        break;
      case 'endSession': endSession(); break;
      case 'menu': S.layer = { type: 'menu' }; render(); break;
      case 'askEnd': S.layer = { type: 'confirmEnd' }; render(); break;
      case 'showLobby': S.layer = null; S.view = 'lobby'; render(); break;
      case 'restartDeck': restartDeck(); break;
      case 'more': moreCards(); break;
      case 'scan': startScan(); break;
      case 'scanPhoto': stopScan(); S.layer = null; render(); scanFromPhoto(); break;
      case 'near': loadNear(); break;
      case 'openNear': {
        var nm = (S.near || []).filter(function (n) { return n.Card.Id === v; })[0];
        if (nm) { S.layer = { type: 'match', entry: entryById(v) || { Card: nm.Card }, near: nm }; render(); }
        break;
      }
      case 'details':
        if (el.classList.contains('sn-card') && el.dataset.dragged) { el.dataset.dragged = ''; break; }
        if (entry) { S.layer = { type: 'details', entry: entry }; render(); }
        break;
      case 'closeLayer': closeLayer(); break;
      case 'like': if (S.layer && S.layer.type !== 'details' && S.layer.type !== 'confirmNope') break; vote('like', null, about); break;
      case 'nope': S.layer = null; tryNope(about); break;
      case 'forceNope': {
        var fan = S.layer.entry.SuperFrom[0];
        S.layer = null; vote('nope', null, about); showToast(t('theyWillKnow', { name: fan.Name })); break;
      }
      case 'super':
        if (!entry) break;
        if (!S.session.SuperLikesLeft) { showToast(t('noSuperLeft')); break; }
        S.layer = { type: 'super', entry: entry, provos: provoSample(4) }; render(); break;
      case 'provoMore':
        if (S.layer && S.layer.type === 'super') { S.layer.provos = provoSample(4, S.layer.provos); render(); }
        break;
      case 'sendSuper': {
        var idx = parseInt(v, 10);
        var list = (S.layer && S.layer.provos) || [];
        var msg = v === 'rnd' ? provoSample(1)[0] : (idx >= 0 ? list[idx] : null);
        S.layer = null; render();
        vote('super', msg, about);
        showToast(t(msg ? 'superSentMsg' : 'superSent'));
        break;
      }
      case 'undo': undo(); break;
      case 'save': {
        var target = (S.layer && S.layer.entry) || entry;
        if (target) toggleSave(target.Card.Id);
        break;
      }
      case 'pick': pickForMe(); break;
      case 'openMatch': S.layer = { type: 'match', entry: entryById(v), picked: isSolo(), seen: true }; render(); break;
      case 'devices': showDevices(S.layer.entry); break;
      case 'playOn': playOn(v, el.getAttribute('data-n')); break;
      case 'watchHere': watchHere(S.layer.entry); break;
      case 'sad': {
        var hb = S.layer;
        S.layer = null; render(); setTimeout(showNext, 50);
        if (!hb || !hb.item) { showToast(t('sadFailed')); break; }
        api('Sessions/' + S.session.Code + '/Sad', 'POST', { ItemId: hb.item })
          .then(function () { showToast(t('sadSent')); })
          .catch(function () { showToast(t('sadFailed')); });
        break;
      }
      case 'rethink': S.layer = null; render(); if (v) voteItem(v, 'like', t('meTooDone')); setTimeout(function () { if (!S.layer) showQueued(); }, 300); break;
      case 'guestsOpen':
        api('Sessions/' + S.session.Code + '/Guests/Open', 'POST').then(function (r) {
          S.guestInvite = { token: r.Invite, until: r.Until };
          S.session.GuestsOpen = true; S.session.GuestsUntil = r.Until;
          render();
        }).catch(function () { showToast(t('guestErr')); });
        break;
      case 'guestsClose':
        api('Sessions/' + S.session.Code + '/Guests/Close', 'POST').then(function () {
          S.guestInvite = null; S.session.GuestsOpen = false; S.session.PendingGuests = []; render();
        }).catch(function () { showToast(t('guestErr')); });
        break;
      case 'guestYes':
      case 'guestNo':
        if (S.layer && S.layer.type === 'guestAsk') { S.layer = null; render(); setTimeout(function () { if (!S.layer) showQueued(); }, 300); }
        api('Sessions/' + S.session.Code + '/Guests/' + encodeURIComponent(v) + '?accept=' + (a === 'guestYes'), 'POST')
          .then(function () { S.session.PendingGuests = (S.session.PendingGuests || []).filter(function (g) { return g.Id !== v; }); pollOnce(); render(); })
          .catch(function () { showToast(t('guestErr')); pollOnce(); });
        break;
      case 'guestRemove':
        api('Sessions/' + S.session.Code + '/Guests/Remove?name=' + encodeURIComponent(v), 'POST').then(pollOnce).catch(function () { showToast(t('guestErr')); });
        break;
      case 'iosSync':
        S.queue.unshift(S.layer);
        S.layer = { type: 'iosSync' }; render();
        break;
      case 'iosSyncOpen':
        try {
          if (window.NativeShell && typeof window.NativeShell.openUrl === 'function') window.NativeShell.openUrl(webAddress(), '_blank');
          else window.open(webAddress(), '_blank');
        } catch (e) { /* ignore */ }
        break;
      case 'iosSyncCopy':
        copyText(webAddress());
        break;
      case 'syncStart': {
        var sEntry = entryById(v);
        var sTitle = sEntry ? sEntry.Card.Title : '';
        S.layer = { type: 'syncHost', item: v, title: sTitle, people: [], busy: true };
        render();
        jf('SyncPlay/New', 'POST', { GroupName: 'Popcorn Match · ' + sTitle })
          .then(function (g) {
            if (g && g.GroupId) return g;
            // Older servers answer without a body: find the group we just made.
            return jf('SyncPlay/List').then(function (list) {
              return (list || []).filter(function (x) { return x.GroupName === 'Popcorn Match · ' + sTitle; }).pop();
            });
          })
          .then(function (g) {
            if (!g || !g.GroupId) throw new Error('no_group');
            if (!S.layer || S.layer.type !== 'syncHost') { jf('SyncPlay/Leave', 'POST').catch(function () {}); return; }
            S.layer.group = g.GroupId; S.layer.people = g.Participants || []; S.layer.busy = false;
            render();
            syncWatch(g.GroupId);
            return api('Sessions/' + S.session.Code + '/SyncPlay', 'POST', { GroupId: g.GroupId, ItemId: v });
          })
          .catch(function (e) { S.layer = null; render(); syncErr(e); });
        break;
      }
      case 'syncGo': {
        var sh = S.layer;
        if (!sh || sh.type !== 'syncHost' || !sh.group) break;
        sh.busy = true; render();
        jf('SyncPlay/SetNewQueue', 'POST', { PlayingQueue: [sh.item], PlayingItemPosition: 0, StartPositionTicks: 0 })
          .then(function () { if (S.syncTimer) clearTimeout(S.syncTimer); S.layer = null; close(); })
          .catch(function (e) { sh.busy = false; render(); syncErr(e); });
        break;
      }
      case 'syncCancel':
        if (S.syncTimer) clearTimeout(S.syncTimer);
        S.layer = null; render();
        jf('SyncPlay/Leave', 'POST').catch(function () {});
        setTimeout(showNext, 50);
        break;
      case 'syncJoin': {
        var si = S.layer;
        if (!si || si.type !== 'syncInvite') break;
        S.layer = null; render();
        jf('SyncPlay/Join', 'POST', { GroupId: si.group })
          .then(function () { showToast(t('syncJoined', { name: si.from })); setTimeout(close, 1800); })
          .catch(function (e) { if (e && (e.status === 400 || e.status === 404)) showToast(t('syncGone')); else syncErr(e); });
        break;
      }
      case 'collOpen': {
        var d = new Date();
        var date = d.toLocaleDateString(S.lang, { day: 'numeric', month: 'long', year: 'numeric' });
        S.layer = { type: 'collection', list: null, choice: 'new', name: t('collDefault', { date: date }) };
        render();
        api('Collections').then(function (r) {
          if (!r || !r.CanManage) { S.layer = null; render(); showToast(t('collNoPerm')); return; }
          if (S.layer && S.layer.type === 'collection') { S.layer.list = r.Collections || []; render(); }
        }).catch(function () { S.layer = null; render(); showToast(t('collErr')); });
        break;
      }
      case 'collPick':
        if (S.layer && S.layer.type === 'collection') { S.layer.choice = v; render(); }
        break;
      case 'collSave': {
        var cl = S.layer;
        if (!cl || cl.type !== 'collection' || cl.busy) break;
        var body = cl.choice === 'new' ? { CollectionId: null, Name: (cl.name || '').trim() } : { CollectionId: cl.choice, Name: null };
        if (cl.choice === 'new' && !body.Name) { showToast(t('collName')); break; }
        cl.busy = true; render();
        api('Sessions/' + S.session.Code + '/Collection', 'POST', body).then(function (r) {
          S.layer = null; render();
          showToast(r.Added ? t('collDone', { n: r.Added, name: r.Name }) : t('collNone', { name: r.Name }));
        }).catch(function (e) {
          cl.busy = false; render();
          showToast(e && e.status === 403 ? t('collNoPerm') : t('collErr'));
        });
        break;
      }
      case 'guestJoin': guestJoin(); break;
      case 'guestLeave': endSession(); break;
      case 'nearLike': if (S.layer) { S.layer = null; render(); } voteItem(v, 'like', t('meTooDone')); break;
      default: break;
    }
  }
  function onChange(e) {
    if (e.target.getAttribute('data-c') === 'unwatched') S.form.unwatched = e.target.checked;
  }
  function onInput(e) {
    S.typed = Date.now();
    if (e.target.getAttribute('data-c') === 'collName' && S.layer && S.layer.type === 'collection') {
      S.layer.name = e.target.value.slice(0, 80);
      return;
    }
    if (e.target.getAttribute('data-c') === 'name') {
      S.form.name = e.target.value.trim().slice(0, 24);
      setKey('localStorage', 'pm-name', S.form.name || null);
    }
    if (e.target.getAttribute('data-c') === 'code') {
      S.form.code = e.target.value.toUpperCase().replace(/[^A-Z0-9]/g, '');
      var btn = S.root.querySelector('[data-a="joinTyped"]');
      if (btn) btn.disabled = !S.form.code;
    }
  }

  /* ---------------------------------------------------------------- entry point in Jellyfin */
  function signedIn() { return !!token(); }

  function isHidden(el) {
    if (!el || !el.isConnected) return true;
    var r = el.getBoundingClientRect();
    var cs = getComputedStyle(el);
    return r.width < 4 || r.height < 4 || cs.display === 'none' || cs.visibility === 'hidden' || cs.opacity === '0';
  }

  function makeEntry(cls) {
    var b = document.createElement('button');
    b.type = 'button';
    b.className = cls;
    b.title = 'Popcorn Match';
    b.setAttribute('aria-label', 'Popcorn Match');
    b.innerHTML = I.cards;
    b.addEventListener('click', function () { open(); });
    return b;
  }

  // SAFETY: never put anything inside Jellyfin's own page. Jellyfin 12's toolbar is drawn by
  // React, and foreign elements inside a React tree can crash the whole interface (in the iOS
  // app that means a blank page that keeps reloading). Our button is a separate element under
  // <body>, floating next to Jellyfin's search icon; nothing of Jellyfin's is touched.
  function searchIcon() {
    var list = document.querySelectorAll('.headerSearchButton, .MuiAppBar-root a[href*="search"], .MuiToolbar-root a[href*="search"], header a[href*="search"], .MuiAppBar-root button[aria-label*="earch"], .MuiAppBar-root button[aria-label*="Cerca"]');
    for (var i = 0; i < list.length; i++) {
      if (!isHidden(list[i])) return list[i];
    }
    return null;
  }

  // True when nothing (a menu, a dialog, the video player) covers the icon.
  function onTop(el) {
    var r = el.getBoundingClientRect();
    var x = r.left + r.width / 2, y = r.top + r.height / 2;
    if (x < 0 || y < 0 || x > innerWidth || y > innerHeight) return false;
    var hit = document.elementFromPoint(x, y);
    return !!hit && (hit === el || el.contains(hit));
  }

  // Jellyfin puts other icons next to search (SyncPlay, cast...). Walk left across that row
  // of icons and return where the row starts, so our button sits before all of them.
  function rowStart(icon) {
    var r = icon.getBoundingClientRect(), mid = r.top + r.height / 2, x = r.left;
    var bar = icon.closest('.MuiToolbar-root, .MuiAppBar-root, header, .skinHeader') || document.body;
    var items = [].slice.call(bar.querySelectorAll('button, a, [role=button]')).filter(function (el) {
      if (el.closest('.sn-header-float') || isHidden(el)) return false;
      var b = el.getBoundingClientRect();
      return b.width > 0 && b.width < 80 && Math.abs(b.top + b.height / 2 - mid) < 12;
    }).map(function (el) { return el.getBoundingClientRect(); });
    for (var moved = true; moved;) {
      moved = false;
      for (var i = 0; i < items.length; i++) {
        if (items[i].left < x - 1 && items[i].right >= x - 24) { x = items[i].left; moved = true; }
      }
    }
    return { left: x, top: r.top, height: r.height };
  }
  function placeFloat(float, icon) {
    var g = rowStart(icon);
    float.style.left = Math.round(g.left - 52) + 'px';
    float.style.top = Math.round(g.top + (g.height - 40) / 2) + 'px';
  }

  function hideEntry(cls) {
    var el = document.querySelector('.' + cls);
    if (el) el.remove();
  }

  function addHeaderButton() {
    var overlayOpen = S.root && S.root.parentNode;
    if (!signedIn() || overlayOpen) { hideEntry('sn-header-float'); hideEntry('sn-fab'); return; }
    var icon = searchIcon();
    var float = document.querySelector('.sn-header-float');
    if (icon && onTop(icon)) {
      hideEntry('sn-fab');
      if (!float) {
        float = makeEntry('sn-header-float');
        float.style.cssText = 'position:fixed;z-index:1200;width:40px;height:40px;margin:0;padding:0;border:0;border-radius:50%;background:transparent;display:flex;align-items:center;justify-content:center;cursor:pointer;';
        document.body.appendChild(float);
      }
      placeFloat(float, icon);
      float.style.color = getComputedStyle(icon).color || '#fff';
      return;
    }
    hideEntry('sn-header-float');
    // No header to sit next to: a floating button on the home screen only.
    var onHome = /^#\/(home|$)/.test(location.hash || '#/');
    if (onHome && !document.querySelector('.sn-fab')) {
      var fab = makeEntry('sn-fab');
      fab.style.cssText = 'position:fixed;right:18px;bottom:96px;z-index:1200;width:56px;height:56px;border-radius:50%;border:0;background:#6D5AE6;color:#fff;display:flex;align-items:center;justify-content:center;box-shadow:0 10px 26px rgba(0,0,0,.45);cursor:pointer;';
      document.body.appendChild(fab);
    } else if (!onHome) hideEntry('sn-fab');
  }

  // A QR/link opens Jellyfin with ?popcornmatch=CODE. If the person still has to sign in,
  // keep the code and join as soon as they are in.
  function checkLink() {
    var m = /[?&]popcornmatch=([A-Za-z0-9]+)/.exec(location.hash + location.search);
    if (m) {
      history.replaceState(null, '', location.href.replace(/([?&])popcornmatch=[A-Za-z0-9]+&?/, '$1').replace(/[?&]$/, ''));
      var v = m[1].toLowerCase();
      if (v === 'off' || v === 'on') return;   // handled at start-up
      setKey('sessionStorage', 'pm-pending', m[1].toUpperCase());
    }
    var pending = getKey('sessionStorage', 'pm-pending');
    if (pending && signedIn()) {
      setKey('sessionStorage', 'pm-pending', null);
      open(pending);
    }
  }

  // The button is looked for only at start-up (a few tries while Jellyfin draws its header),
  // then never again. Changing page only shows or hides it (on the home screen only), so it
  // never sits on top of the video player. If it can't be placed, Popcorn Match simply stays
  // reachable through a link or the console; nothing keeps running.
  var tries = 0, placed = false;
  function safe(fn) { try { fn(); } catch (e) { if (window.console) console.warn('Popcorn Match:', e); } }
  function onHomePage() { return /^#\/(home|$)/.test(location.hash || '#/'); }
  // True while Jellyfin is playing or showing a video (player page, a playing <video>, fullscreen).
  function videoActive() {
    if (/^#\/(video|nowplaying|queue)/i.test(location.hash || '')) return true;
    if (document.fullscreenElement || document.webkitFullscreenElement) return true;
    var vids = document.getElementsByTagName('video');
    for (var i = 0; i < vids.length; i++) {
      var r = vids[i].getBoundingClientRect();
      if (!vids[i].paused || (r.width > 80 && r.height > 60)) return true;
    }
    var vp = document.querySelector('.videoPlayerContainer');
    return !!(vp && !isHidden(vp));
  }
  function showEntry() {
    var el = document.querySelector('.sn-header-float, .sn-fab');
    if (!el) return;
    var show = onHomePage() && !(S.root && S.root.parentNode) && !videoActive();
    el.style.display = show ? 'flex' : 'none';
    if (show && el.classList.contains('sn-header-float')) {
      var icon = searchIcon();
      if (icon && icon.getBoundingClientRect().width) placeFloat(el, icon);
    }
  }
  var placing = false;
  function tryPlace() {
    if (placed) { placing = false; return; }
    if (!signedIn()) { placing = false; return; }   // retried after sign-in (page change)
    tries++;
    var icon = searchIcon();
    if ((icon && onTop(icon)) || (tries >= 15 && onHomePage())) {
      addHeaderButton(); placed = true; placing = false;
      setTimeout(function () { safe(showEntry); }, 2000);
      setTimeout(function () { safe(showEntry); }, 6000);
      return;
    }
    if (tries < 15) setTimeout(function () { safe(tryPlace); }, 1000);
    else placing = false;
  }
  function startPlacing() {
    if (placed || placing) return;
    placing = true; tries = 0;
    safe(tryPlace);
  }

  if (GUEST) {
    // Guest page: no Jellyfin interface here, just the session.
    document.addEventListener('visibilitychange', function () { if (!document.hidden && S.poll) pollOnce(); });
    // A new invite opened in the same tab.
    window.addEventListener('hashchange', function () {
      if (/^#[A-Za-z0-9_-]{43}$/.test(location.hash) && !S.session && !guestSecret()) safe(guestStart);
    });
    safe(guestStart);
    return;
  }

  window.addEventListener('hashchange', function () {
    setTimeout(function () {
      safe(checkLink);
      if (!placed) startPlacing();      // e.g. signed in after start-up
      safe(showEntry);
    }, 300);
  });
  window.addEventListener('resize', function () { safe(showEntry); }, { passive: true });
  var entryCheck = null;
  function checkEntrySoon() {
    if (entryCheck) clearTimeout(entryCheck);
    entryCheck = setTimeout(function () { entryCheck = null; safe(showEntry); }, 250);
  }
  ['play', 'playing', 'pause', 'ended', 'emptied'].forEach(function (name) {
    document.addEventListener(name, checkEntrySoon, true);
  });
  // A film started on this device (SyncPlay, "Watch here"...): get out of the way.
  document.addEventListener('playing', function (e) {
    if (e.target && e.target.tagName === 'VIDEO' && S.root && S.root.parentNode && !S.root.contains(e.target)) safe(close);
  }, true);
  document.addEventListener('fullscreenchange', checkEntrySoon);
  document.addEventListener('webkitfullscreenchange', checkEntrySoon);
  window.addEventListener('popstate', checkEntrySoon);
  ['pushState', 'replaceState'].forEach(function (name) {
    var original = history[name];
    if (typeof original !== 'function') return;
    history[name] = function () {
      var result = original.apply(this, arguments);
      checkEntrySoon();
      return result;
    };
  });
  document.addEventListener('visibilitychange', function () { if (!document.hidden && S.poll) pollOnce(); });
  setTimeout(function () { safe(ensureStyles); safe(checkLink); startPlacing(); }, 800);

  window.PopcornMatch = { open: open, close: close };
})();
