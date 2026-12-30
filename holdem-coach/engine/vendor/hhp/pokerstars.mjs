var __create = Object.create;
var __defProp = Object.defineProperty;
var __getOwnPropDesc = Object.getOwnPropertyDescriptor;
var __getOwnPropNames = Object.getOwnPropertyNames;
var __getProtoOf = Object.getPrototypeOf;
var __hasOwnProp = Object.prototype.hasOwnProperty;
var __commonJS = (cb, mod) => function __require() {
  return mod || (0, cb[__getOwnPropNames(cb)[0]])((mod = { exports: {} }).exports, mod), mod.exports;
};
var __copyProps = (to, from, except, desc) => {
  if (from && typeof from === "object" || typeof from === "function") {
    for (let key of __getOwnPropNames(from))
      if (!__hasOwnProp.call(to, key) && key !== except)
        __defProp(to, key, { get: () => from[key], enumerable: !(desc = __getOwnPropDesc(from, key)) || desc.enumerable });
  }
  return to;
};
var __toESM = (mod, isNodeMode, target) => (target = mod != null ? __create(__getProtoOf(mod)) : {}, __copyProps(
  // If the importer is in node compatibility mode or this is not an ESM
  // file that has been converted to a CommonJS file using a Babel-
  // compatible transform (i.e. "__esModule" has not been set), then set
  // "default" to the CommonJS "module.exports" for node compatibility.
  isNodeMode || !mod || !mod.__esModule ? __defProp(target, "default", { value: mod, enumerable: true }) : target,
  mod
));

// hhp/package/node_modules/hhp-util/tweaks.js
var require_tweaks = __commonJS({
  "C:/Users/YX/AppData/Local/Temp/holdem-js-parser-audit/hhp/package/node_modules/hhp-util/tweaks.js"(exports, module) {
    "use strict";
    function priceFreeroll(line) {
      return line.replace(/Freeroll/i, "$0.00+$0.00 USD");
    }
    module.exports = { priceFreeroll };
  }
});

// hhp/package/node_modules/ntz/ntz.js
var require_ntz = __commonJS({
  "C:/Users/YX/AppData/Local/Temp/holdem-js-parser-audit/hhp/package/node_modules/ntz/ntz.js"(exports, module) {
    "use strict";
    var zoneMap = /* @__PURE__ */ new Map([
      // more common
      [/ CDT/, " GMT-05"],
      [/ CEST/, " GMT+02"],
      [/ CET/, " GMT+01"],
      [/ ACDT/, " GMT+10:30"],
      [/ ACST/, " GMT+09:30"],
      [/ ACT/, " GMT-05"],
      [/ ACWST/, " GMT+08:45"],
      [/ ADT/, " GMT-03"],
      [/ AEDT/, " GMT+11"],
      [/ AEST/, " GMT+10"],
      [/ AFT/, " GMT+04:30"],
      [/ AKDT/, " GMT-08"],
      [/ AKST/, " GMT-09"],
      [/ AMST/, " GMT-03"],
      [/ AMT/, " GMT+04"],
      [/ ART/, " GMT-03"],
      [/ AST/, " GMT-04"],
      [/ AWST/, " GMT+08"],
      [/ AZOST/, " GMT+00"],
      [/ AZOT/, " GMT-01"],
      [/ AZT/, " GMT+04"],
      [/ BDT/, " GMT+08"],
      [/ BIOT/, " GMT+06"],
      [/ BIT/, " GMT-12"],
      [/ BOT/, " GMT-04"],
      [/ BRST/, " GMT-02"],
      [/ BRT/, " GMT-03"],
      [/ BST/, " GMT+01"],
      [/ BTT/, " GMT+06"],
      [/ CAT/, " GMT+02"],
      [/ CCT/, " GMT+06:30"],
      [/ CHADT/, " GMT+13:45"],
      [/ CHAST/, " GMT+12:45"],
      [/ CHOT/, " GMT+08"],
      [/ CHOST/, " GMT+09"],
      [/ CHST/, " GMT+10"],
      [/ CHUT/, " GMT+10"],
      [/ CIST/, " GMT-08"],
      [/ CIT/, " GMT+08"],
      [/ CKT/, " GMT-10"],
      [/ CLST/, " GMT-03"],
      [/ CLT/, " GMT-04"],
      [/ COST/, " GMT-04"],
      [/ COT/, " GMT-05"],
      [/ CST/, " GMT-06"],
      [/ CT/, " GMT+08"],
      [/ CVT/, " GMT-01"],
      [/ CWST/, " GMT+08:45"],
      [/ CXT/, " GMT+07"],
      [/ DAVT/, " GMT+07"],
      [/ DDUT/, " GMT+10"],
      [/ DFT/, " GMT+01"],
      [/ EASST/, " GMT-05"],
      [/ EAST/, " GMT-06"],
      [/ EAT/, " GMT+03"],
      [/ ECT/, " GMT-05"],
      [/ EDT/, " GMT-04"],
      [/ EEST/, " GMT+03"],
      [/ EET/, " GMT+02"],
      [/ EGST/, " GMT+00"],
      [/ EGT/, " GMT-01"],
      [/ EIT/, " GMT+09"],
      [/ EST/, " GMT-05"],
      [/ FET/, " GMT+03"],
      [/ FJT/, " GMT+12"],
      [/ FKST/, " GMT-03"],
      [/ FKT/, " GMT-04"],
      [/ FNT/, " GMT-02"],
      [/ GALT/, " GMT-06"],
      [/ GAMT/, " GMT-09"],
      [/ GET/, " GMT+04"],
      [/ GFT/, " GMT-03"],
      [/ GILT/, " GMT+12"],
      [/ GIT/, " GMT-09"],
      [/ GMT/, " GMT+00"],
      [/ GST/, " GMT+04"],
      [/ GYT/, " GMT-04"],
      [/ HDT/, " GMT-09"],
      [/ HAEC/, " GMT+02"],
      [/ HST/, " GMT-10"],
      [/ HKT/, " GMT+08"],
      [/ HMT/, " GMT+05"],
      [/ HOVST/, " GMT+08"],
      [/ HOVT/, " GMT+07"],
      [/ ICT/, " GMT+07"],
      [/ IDLW/, " GMT-12"],
      [/ IDT/, " GMT+03"],
      [/ IOT/, " GMT+03"],
      [/ IRDT/, " GMT+04:30"],
      [/ IRKT/, " GMT+08"],
      [/ IRST/, " GMT+03:30"],
      [/ IST/, " GMT+01"],
      [/ JST/, " GMT+09"],
      [/ KALT/, " GMT+02"],
      [/ KGT/, " GMT+06"],
      [/ KOST/, " GMT+11"],
      [/ KRAT/, " GMT+07"],
      [/ KST/, " GMT+09"],
      [/ LHST/, " GMT+10:30"],
      [/ LINT/, " GMT+14"],
      [/ MAGT/, " GMT+12"],
      [/ MART/, " GMT-09:30"],
      [/ MAWT/, " GMT+05"],
      [/ MDT/, " GMT-06"],
      [/ MET/, " GMT+01"],
      [/ MEST/, " GMT+02"],
      [/ MHT/, " GMT+12"],
      [/ MIST/, " GMT+11"],
      [/ MIT/, " GMT-09:30"],
      [/ MMT/, " GMT+06:30"],
      [/ MSK/, " GMT+03"],
      [/ MST/, " GMT-07"],
      [/ MUT/, " GMT+04"],
      [/ MVT/, " GMT+05"],
      [/ MYT/, " GMT+08"],
      [/ NCT/, " GMT+11"],
      [/ NDT/, " GMT-02:30"],
      [/ NFT/, " GMT+11"],
      [/ NPT/, " GMT+05:45"],
      [/ NST/, " GMT-03:30"],
      [/ NT/, " GMT-03:30"],
      [/ NUT/, " GMT-11"],
      [/ NZDT/, " GMT+13"],
      [/ NZST/, " GMT+12"],
      [/ OMST/, " GMT+06"],
      [/ ORAT/, " GMT+05"],
      [/ PDT/, " GMT-07"],
      [/ PET/, " GMT-05"],
      [/ PETT/, " GMT+12"],
      [/ PGT/, " GMT+10"],
      [/ PHOT/, " GMT+13"],
      [/ PHT/, " GMT+08"],
      [/ PKT/, " GMT+05"],
      [/ PMDT/, " GMT-02"],
      [/ PMST/, " GMT-03"],
      [/ PONT/, " GMT+11"],
      [/ PST/, " GMT-08"],
      [/ PYST/, " GMT-03"],
      [/ PYT/, " GMT-04"],
      [/ RET/, " GMT+04"],
      [/ ROTT/, " GMT-03"],
      [/ SAKT/, " GMT+11"],
      [/ SAMT/, " GMT+04"],
      [/ SAST/, " GMT+02"],
      [/ SBT/, " GMT+11"],
      [/ SCT/, " GMT+04"],
      [/ SDT/, " GMT-10"],
      [/ SGT/, " GMT+08"],
      [/ SLST/, " GMT+05:30"],
      [/ SRET/, " GMT+11"],
      [/ SRT/, " GMT-03"],
      [/ SST/, " GMT-11"],
      [/ SYOT/, " GMT+03"],
      [/ TAHT/, " GMT-10"],
      [/ THA/, " GMT+07"],
      [/ TFT/, " GMT+05"],
      [/ TJT/, " GMT+05"],
      [/ TKT/, " GMT+13"],
      [/ TLT/, " GMT+09"],
      [/ TMT/, " GMT+05"],
      [/ TRT/, " GMT+03"],
      [/ TOT/, " GMT+13"],
      [/ TVT/, " GMT+12"],
      [/ ULAST/, " GMT+09"],
      [/ ULAT/, " GMT+08"],
      [/ UYST/, " GMT-02"],
      [/ UYT/, " GMT-03"],
      [/ UZT/, " GMT+05"],
      [/ VET/, " GMT-04"],
      [/ VLAT/, " GMT+10"],
      [/ VOLT/, " GMT+04"],
      [/ VOST/, " GMT+06"],
      [/ VUT/, " GMT+11"],
      [/ WAKT/, " GMT+12"],
      [/ WAST/, " GMT+02"],
      [/ WAT/, " GMT+01"],
      [/ WEST/, " GMT+01"],
      [/ WET/, " GMT+00"],
      [/ WIT/, " GMT+07"],
      [/ WST/, " GMT+08"],
      [/ YAKT/, " GMT+09"],
      [/ YEKT/, " GMT+05"],
      [/ YEKST/, " GMT+06"]
    ]);
    function ntz(s) {
      for (const [zone, replacement] of zoneMap) {
        if (zone.test(s)) return s.replace(zone, replacement);
      }
      return s;
    }
    ntz.zoneMap = zoneMap;
    module.exports = ntz;
  }
});

// hhp/package/node_modules/hhp-util/string.js
var require_string = __commonJS({
  "C:/Users/YX/AppData/Local/Temp/holdem-js-parser-audit/hhp/package/node_modules/hhp-util/string.js"(exports, module) {
    "use strict";
    var ntz = require_ntz();
    function trimLine(line) {
      return line.trim();
    }
    function emptyLine(line) {
      return line.length;
    }
    function safeLower(s) {
      return typeof s === "undefined" ? void 0 : s.toLowerCase();
    }
    function safeUpper(s) {
      return typeof s === "undefined" ? void 0 : s.toUpperCase();
    }
    function safeFirstUpper(s) {
      return typeof s === "undefined" || s.length < 1 ? s : s[0].toUpperCase() + s.slice(1);
    }
    function safeTrim(s) {
      return typeof s === "undefined" ? void 0 : s.trim();
    }
    function safeParseInt(s) {
      return typeof s === "undefined" ? void 0 : parseInt(s);
    }
    function safeParseFloat(s) {
      return typeof s === "undefined" ? void 0 : typeof s === "string" ? parseFloat(s.replace(/[, ]/g, "")) : s;
    }
    function dateInfoFromString(s) {
      const d = new Date(ntz(s));
      return {
        year: d.getUTCFullYear(),
        month: d.getUTCMonth() + 1,
        day: d.getUTCDate(),
        hour: d.getUTCHours(),
        min: d.getUTCMinutes(),
        sec: d.getUTCSeconds(),
        timezone: "GMT"
      };
    }
    module.exports = {
      trimLine,
      emptyLine,
      safeLower,
      safeUpper,
      safeFirstUpper,
      safeTrim,
      safeParseInt,
      safeParseFloat,
      dateInfoFromString
    };
  }
});

// hhp/package/lib/holdem/base.js
var require_base = __commonJS({
  "C:/Users/YX/AppData/Local/Temp/holdem-js-parser-audit/hhp/package/lib/holdem/base.js"(exports, module) {
    "use strict";
    var stringUtil = require_string();
    var safeParseInt = stringUtil.safeParseInt;
    var safeParseFloat = stringUtil.safeParseFloat;
    var safeTrim = stringUtil.safeTrim;
    var safeLower = stringUtil.safeLower;
    var safeUpper = stringUtil.safeUpper;
    var safeFirstUpper = stringUtil.safeFirstUpper;
    var priceFreeroll = require_tweaks().priceFreeroll;
    function showAction(match, type, line, lineno) {
      const action = {
        player: safeTrim(match[1]),
        type,
        card1: safeFirstUpper(safeTrim(match[2])),
        card2: safeFirstUpper(safeTrim(match[3])),
        metadata: {
          lineno,
          raw: line
        }
      };
      if (match[4] != null) action.desc = match[4];
      return action;
    }
    function actionType(s) {
      s = s.replace(/(ed|s)$/, "").toLowerCase();
      if (/^fold/.test(s)) return "fold";
      if (/all-in\(raise\)/.test(s)) return "raise";
      if (/all-in\(bet\)/.test(s)) return "bet";
      if (/all-in/i.test(s)) return "call";
      return s;
    }
    var HandHistoryParser = class {
      constructor(lines, opts) {
        this._lines = lines;
        this._infoOnly = opts && opts.infoOnly;
        this._posted = false;
        this._sawPreflop = false;
        this._sawFlop = false;
        this._sawTurn = false;
        this._sawRiver = false;
        this._sawShowdown = false;
        this._sawSummary = false;
        this.hand = {
          seats: [],
          posts: [],
          preflop: [],
          flop: [],
          turn: [],
          river: [],
          showdown: [],
          summary: []
        };
        this._revealedCards = {};
      }
      _preflopIndicator(line, lineno) {
        return this._preflopIndicatorRx.test(line);
      }
      _showdownIndicator(line, lineno) {
        return this._showdownIndicatorRx.test(line);
      }
      _summaryIndicator(line, lineno) {
        return this._summaryIndicatorRx.test(line);
      }
      _identifyPokerType(s) {
        if (typeof s === "undefined") return void 0;
        return /hold'?em/i.test(s) ? "holdem" : /omaha/i.test(s) ? "omaha" : "not yet supported";
      }
      _identifyLimit(s) {
        if (typeof s === "undefined") return void 0;
        return /(no ?limit|nl)/i.test(s) ? "nolimit" : /(pot ?limit|pl)/i.test(s) ? "potlimit" : "not yet supported";
      }
      _identifySummaryPosition(s) {
        if (s == null) return "";
        const lower = s.trim().toLowerCase();
        return lower === "button" ? "bu" : lower === "big blind" ? "bb" : lower === "small blind" ? "sb" : "unknown";
      }
      _readInfo(line, lineno) {
        line = priceFreeroll(line);
        const gameType = this._gameType();
        const handInfo = this._handInfoRx(gameType);
        const handInfoRx = handInfo.rx;
        const idxs = handInfo.idxs;
        const match = line.match(handInfoRx);
        if (match == null) return;
        const info = this.hand.info = {};
        if (idxs.room != null) info.room = safeLower(match[idxs.room]);
        if (idxs.handid != null) info.handid = match[idxs.handid];
        if (idxs.currency != null) info.currency = match[idxs.currency];
        if (idxs.pokertype != null) info.pokertype = this._identifyPokerType(match[idxs.pokertype]);
        if (idxs.limit != null) info.limit = this._identifyLimit(match[idxs.limit]);
        if (idxs.sb != null) info.sb = safeParseFloat(match[idxs.sb]);
        if (idxs.bb != null) info.bb = safeParseFloat(match[idxs.bb]);
        if (idxs.year != null) info.year = safeParseInt(match[idxs.year]);
        if (idxs.month != null) info.month = safeParseInt(match[idxs.month]);
        if (idxs.day != null) info.day = safeParseInt(match[idxs.day]);
        if (idxs.hour != null) info.hour = safeParseInt(match[idxs.hour]);
        if (idxs.min != null) info.min = safeParseInt(match[idxs.min]);
        if (idxs.sec != null) info.sec = safeParseInt(match[idxs.sec]);
        if (idxs.timezone != null) info.timezone = safeUpper(match[idxs.timezone]);
        if (idxs.gameno != null) info.gameno = match[idxs.gameno];
        if (idxs.level != null) info.level = safeTrim(safeLower(match[idxs.level]));
        info.gametype = gameType;
        info.metadata = { lineno, raw: line };
        if (idxs.donation != null && idxs.rake != null) {
          const donation = safeParseFloat(match[idxs.donation]);
          const rake = safeParseFloat(match[idxs.rake]);
          info.donation = safeParseFloat(donation);
          info.rake = safeParseFloat(rake);
          info.buyin = donation + rake;
        }
        if (idxs.tableno != null) {
          const tableno = gameType === "tournament" ? safeParseInt(match[idxs.tableno]) : match[idxs.tableno];
          this.hand.table = { tableno };
        }
        return true;
      }
      _readTable(line, lineno) {
        const gameType = this._gameType();
        const table = this._tableRx(gameType);
        if (table == null) return;
        const tableRx = table.rx;
        const idxs = table.idxs;
        const match = line.match(tableRx);
        if (!match) return;
        if (this.hand.table == null) this.hand.table = {};
        const info = this.hand.table;
        if (idxs.tableno != null) {
          const tableno = gameType === "tournament" ? safeParseInt(match[idxs.tableno]) : match[idxs.tableno];
          info.tableno = tableno;
        }
        if (idxs.maxseats != null) info.maxseats = safeParseInt(match[idxs.maxseats]);
        if (idxs.button != null) info.button = safeParseInt(match[idxs.button]);
        info.metadata = { lineno, raw: line };
        return true;
      }
      _readSeat(line, lineno) {
        const match = line.match(this._seatInfoRx);
        if (!match) return;
        this.hand.seats.push({
          seatno: safeParseInt(match[1]),
          player: safeTrim(match[2]),
          chips: safeParseFloat(match[3]),
          metadata: {
            lineno,
            raw: line
          }
        });
        return true;
      }
      _postType(s) {
        const lower = s.toLowerCase();
        return lower === "ante" || lower === "ante chip" ? "ante" : lower === "big blind" ? "bb" : lower === "small blind" ? "sb" : "unknown";
      }
      _readPost(line, lineno) {
        const match = line.match(this._postRx);
        if (!match) return;
        const type = this._postType(match[2]);
        const amount = safeParseFloat(match[3]);
        this.hand.posts.push({
          player: safeTrim(match[1]),
          type,
          amount,
          metadata: {
            lineno,
            raw: line
          }
        });
        if (type === "ante" && !this.hand.info.ante) this.hand.info.ante = amount;
        return true;
      }
      _setHeroHoleCards(player, card1, card2, line, lineno) {
        this.hand.hero = safeTrim(player);
        this.hand.holecards = {
          card1: safeFirstUpper(safeTrim(card1)),
          card2: safeFirstUpper(safeTrim(card2)),
          metadata: {
            lineno,
            raw: line
          }
        };
        return {
          card1: this.hand.holecards.card1,
          card2: this.hand.holecards.card2
        };
      }
      _readHoleCards(line, lineno) {
        const match = line.match(this._holecardsRx);
        if (!match) return;
        this._setHeroHoleCards(match[1], match[2], match[3], line, lineno);
        return true;
      }
      // only applies to Ignition which reveals all player's cards
      _readRevealedCards(line, lineno) {
        const match = line.match(this._revealRx);
        if (!match) return;
        const player = safeTrim(match[1]);
        var cards;
        if (/\[ME]$/.test(player)) {
          cards = this._setHeroHoleCards(player, match[2], match[3], line, lineno);
        } else {
          const action = showAction(match, "reveal", line, lineno);
          cards = { card1: action.card1, card2: action.card2 };
          this.hand.showdown.push(action);
        }
        this._revealedCards[player] = cards;
        return true;
      }
      _readStreet(line, lineno) {
        const match = line.match(this._streetIndicatorRx);
        if (!match) return;
        this.hand.board = {
          card1: safeFirstUpper(safeTrim(match[2])),
          card2: safeFirstUpper(safeTrim(match[3])),
          card3: safeFirstUpper(safeTrim(match[4])),
          card4: safeFirstUpper(safeTrim(match[5])),
          card5: safeFirstUpper(safeTrim(match[6])),
          metadata: {
            lineno,
            raw: line
          }
        };
        if (match[1] === "FLOP") {
          this._sawFlop = true;
        }
        if (match[1] === "TURN") {
          this._sawTurn = true;
          this.hand.board.card4 = this.hand.board.card5;
          this.hand.board.card5 = void 0;
        }
        if (match[1] === "RIVER") this._sawRiver = true;
        return true;
      }
      //
      // Showdown
      //
      _readShowdownShow(line, lineno) {
        const match = line.match(this._showRx);
        if (!match) return;
        const action = showAction(match, "show", line, lineno);
        this.hand.showdown.push(action);
        return true;
      }
      _readShowdownMuck(line, lineno) {
        const match = line.match(this._muckRx);
        if (!match) return;
        const action = {
          player: safeTrim(match[1]),
          type: "muck",
          metadata: {
            lineno,
            raw: line
          }
        };
        if (match[2] != null && match[3] != null) {
          action.card1 = safeFirstUpper(safeTrim(match[2]));
          action.card2 = safeFirstUpper(safeTrim(match[3]));
        }
        if (match[4] != null) action.desc = safeTrim(safeLower(match[4]));
        this.hand.showdown.push(action);
        return true;
      }
      _readShowdownFinish(line, lineno) {
        const match = line.match(this._finishRx);
        if (!match) return;
        const action = {
          player: safeTrim(match[1]),
          type: "finish",
          place: safeParseInt(match[2]) || null,
          amount: safeParseFloat(match[3]) || null,
          metadata: {
            lineno,
            raw: line
          }
        };
        this.hand.showdown.push(action);
        return true;
      }
      _readShowdown(line, lineno) {
        if (this._readShowdownShow(line, lineno)) return true;
        if (this._readShowdownMuck(line, lineno)) return true;
        if (this._readShowdownFinish(line, lineno)) return true;
        if (this._readCollect(line, lineno)) return true;
        return false;
      }
      //
      // Summary
      //
      _readSummarySinglePot(line, lineno) {
        var idx = 1;
        const match = line.match(this._summarySinglePotRx);
        if (!match) return false;
        const amount = safeParseFloat(match[idx++]);
        const action = {
          type: "pot",
          single: true,
          amount,
          metadata: {
            lineno,
            raw: line
          }
        };
        if (match[idx] != null) action.rake = safeParseFloat(match[idx++]);
        this.hand.summary.push(action);
        return true;
      }
      _readSummarySplitPot(line, lineno) {
        if (this._summarySplitPotRx == null) return false;
        var idx = 1;
        const match = line.match(this._summarySplitPotRx);
        if (!match) return false;
        const amount = safeParseFloat(match[idx++]);
        const main = safeParseFloat(match[idx++]);
        const side = safeParseFloat(match[idx++]);
        const action = {
          type: "pot",
          single: false,
          amount,
          main,
          side,
          metadata: {
            lineno,
            raw: line
          }
        };
        if (match[idx] != null) action.rake = safeParseFloat(match[idx++]);
        this.hand.summary.push(action);
        return true;
      }
      _readSummaryBoard(line, lineno) {
        const match = line.match(this._summaryBoardRx);
        if (!match) return;
        this.hand.board = {
          card1: safeFirstUpper(safeTrim(match[1])),
          card2: safeFirstUpper(safeTrim(match[2])),
          card3: safeFirstUpper(safeTrim(match[3])),
          card4: safeFirstUpper(safeTrim(match[4])),
          card5: safeFirstUpper(safeTrim(match[5])),
          metadata: {
            lineno,
            raw: line
          }
        };
      }
      _readSummaryMucked(line, lineno) {
        var idx = 1;
        const match = line.match(this._summaryMuckedRx);
        if (!match) return false;
        const seatno = safeParseInt(match[idx++]);
        const player = safeTrim(match[idx++]);
        const position = this._summaryIncludesPosition ? this._identifySummaryPosition(match[idx++]) : this._positionFrom(player, seatno);
        const card1 = safeFirstUpper(safeTrim(match[idx++]));
        const card2 = safeFirstUpper(safeTrim(match[idx++]));
        this.hand.summary.push({
          type: "muck",
          seatno,
          player,
          position,
          card1,
          card2,
          metadata: {
            lineno,
            raw: line
          }
        });
        return true;
      }
      _readSummaryShowedWon(line, lineno) {
        var idx = 1;
        const match = line.match(this._summaryShowedWonRx);
        if (!match) return false;
        const seatno = safeParseInt(match[idx++]);
        const player = safeTrim(match[idx++]);
        const position = this._summaryIncludesPosition ? this._identifySummaryPosition(match[idx++]) : this._positionFrom(player, seatno);
        const card1 = safeFirstUpper(safeTrim(match[idx++]));
        const card2 = safeFirstUpper(safeTrim(match[idx++]));
        const amount = safeParseFloat(match[idx++]);
        const description = safeTrim(match[idx++]);
        this.hand.summary.push({
          type: "showed",
          won: true,
          seatno,
          player,
          position,
          card1,
          card2,
          amount,
          description,
          metadata: {
            lineno,
            raw: line
          }
        });
        return true;
      }
      _readSummaryShowedLost(line, lineno) {
        var idx = 1;
        const match = line.match(this._summaryShowedLostRx);
        if (!match) return false;
        const seatno = safeParseInt(match[idx++]);
        const player = safeTrim(match[idx++]);
        const position = this._summaryIncludesPosition ? this._identifySummaryPosition(match[idx++]) : this._positionFrom(player, seatno);
        const card1 = safeFirstUpper(safeTrim(match[idx++]));
        const card2 = safeFirstUpper(safeTrim(match[idx++]));
        const description = safeTrim(match[idx++]);
        this.hand.summary.push({
          type: "showed",
          won: false,
          seatno,
          player,
          position,
          card1,
          card2,
          description,
          metadata: {
            lineno,
            raw: line
          }
        });
        return true;
      }
      _readSummaryFolded(line, lineno) {
        var idx = 1;
        const match = line.match(this._summaryFoldedRx);
        if (!match) return false;
        const seatno = safeParseInt(match[idx++]);
        const player = safeTrim(match[idx++]);
        const position = this._summaryIncludesPosition ? this._identifySummaryPosition(match[idx++]) : this._positionFrom(player, seatno);
        const streetIndicator = safeLower(safeTrim(match[idx++]));
        const street = streetIndicator === "before flop" ? "preflop" : streetIndicator === "before the flop" ? "preflop" : streetIndicator === "on the flop" ? "flop" : streetIndicator === "on the turn" ? "turn" : streetIndicator === "on the river" ? "river" : "unknown";
        const bet = match[idx++] == null;
        this.hand.summary.push({
          type: "folded",
          seatno,
          player,
          position,
          street,
          bet,
          metadata: {
            lineno,
            raw: line
          }
        });
        return true;
      }
      _readSummaryCollected(line, lineno) {
        var idx = 1;
        const match = line.match(this._summaryCollectedRx);
        if (!match) return false;
        const seatno = safeParseInt(match[idx++]);
        const player = safeTrim(match[idx++]);
        const position = this._summaryIncludesPosition ? this._identifySummaryPosition(match[idx++]) : this._positionFrom(player, seatno);
        const amount = safeParseFloat(match[idx++]);
        this.hand.summary.push({
          type: "collected",
          seatno,
          player,
          position,
          amount,
          metadata: {
            lineno,
            raw: line
          }
        });
        return true;
      }
      // All info in summary is already encoded in the hand, but we parse it out anyways in order to
      // provide all the info we need to write the entire hand history from this info, i.e. when
      // converting from one site format to another.
      _readSummary(line, lineno) {
        if (this._summarySinglePotRx != null && this._readSummarySinglePot(line, lineno)) return true;
        if (this._summarySplitPotRx != null && this._readSummarySplitPot(line, lineno)) return true;
        if (this._summaryBoardRx != null && this._readSummaryBoard(line, lineno)) return true;
        if (this._summaryMuckedRx != null && this._readSummaryMucked(line, lineno)) return true;
        if (this._summaryShowedLostRx != null && this._readSummaryShowedLost(line, lineno)) return true;
        if (this._summaryShowedWonRx != null && this._readSummaryShowedWon(line, lineno)) return true;
        if (this._summaryFoldedRx != null && this._readSummaryFolded(line, lineno)) return true;
        if (this._summaryCollectedRx != null && this._readSummaryCollected(line, lineno)) return true;
        return false;
      }
      _readAction(line, lineno) {
        if (this._readBetReturned(line, lineno)) return true;
        const match = line.match(this._actionRx);
        if (!match) return false;
        const type = actionType(match[2]);
        const action = {
          player: safeTrim(match[1]),
          type,
          amount: safeParseFloat(match[3])
        };
        if (type === "raise") {
          action.raiseTo = safeParseFloat(match[4]);
          action.allin = !!match[5] || /all-in/i.test(match[2]);
          if (action.raiseTo == null) {
            action.raiseTo = action.amount;
            action.amount = null;
          }
        } else if (type === "call" || type === "bet") {
          action.allin = !!match[5] || /all-in/i.test(match[2]);
        }
        action.metadata = { lineno, raw: line };
        this._addAction(action, line, lineno);
        return true;
      }
      _readCollect(line, lineno) {
        const match = line.match(this._collectRx);
        if (!match) return false;
        const action = {
          player: safeTrim(match[1]),
          type: "collect",
          amount: safeParseFloat(match[2]),
          pot: safeTrim(match[3]) || null
        };
        this._addAction(action, line, lineno);
        return true;
      }
      _readBetReturned(line, lineno) {
        if (this._betReturnedRx == null) return false;
        const match = line.match(this._betReturnedRx);
        if (!match) return false;
        const action = {
          player: safeTrim(match[2]),
          type: "bet-returned",
          amount: safeParseFloat(match[1])
        };
        this._addAction(action, line, lineno);
        return true;
      }
      _addAction(action, line, lineno) {
        action.metadata = { lineno, raw: line };
        if (this._sawShowdown) {
          this.hand.showdown.push(action);
        } else if (this._sawRiver) {
          this.hand.river.push(action);
        } else if (this._sawTurn) {
          this.hand.turn.push(action);
        } else if (this._sawFlop) {
          this.hand.flop.push(action);
        } else {
          this.hand.preflop.push(action);
        }
      }
      _isdone(line, lineno, lines) {
        return false;
      }
      parse() {
        this._cachedGameType = null;
        const lines = this._lines;
        for (var i = 0; i < lines.length; i++) {
          if (this._isdone(lines[i], i, lines)) break;
          if (this._sawSummary) {
            if (this._readSummary(lines[i], i)) continue;
          } else {
            this._sawSummary = this._summaryIndicator(lines[i], i);
            if (this._sawSummary) continue;
          }
          if (this._sawShowdown) {
            if (this._readShowdown(lines[i], i)) continue;
          } else {
            this._sawShowdown = this._showdownIndicator(lines[i], i);
            if (this._sawShowdown) {
              if (this._noseparateShowdownLine) i--;
              continue;
            }
          }
          if (this._sawPreflop) {
            if (!this._sawFlop && !this.hand.holecards) {
              if (this._revealRx == null) {
                if (this._readHoleCards(lines[i], i)) {
                  this._sawPreflop = true;
                  continue;
                }
              } else {
                if (this._revealRx != null) {
                  if (this._readRevealedCards(lines[i], i)) {
                    i++;
                    while (this._readRevealedCards(lines[i], i)) i++;
                    i--;
                  }
                  this._sawPreflop = true;
                  continue;
                }
              }
            }
            if (this._readStreet(lines[i], i)) continue;
            if (this._readAction(lines[i], i)) continue;
            if (this._readCollect(lines[i], i)) continue;
          } else {
            this._sawPreflop = this._preflopIndicator(lines[i], i);
            if (this._sawPreflop) continue;
            if (this._readPost(lines[i], i)) {
              this._posted = true;
              continue;
            }
          }
          if (!this._posted) {
            if (this.hand.info == null) {
              const signal = this._readInfo(lines[i], i, lines);
              if (signal != null) {
                if (this._infoOnly) return this.hand.info;
                if (typeof signal === "number") i += signal;
                continue;
              }
            }
            if (this.hand.table == null) {
              const signal = this._readTable(lines[i], i, lines);
              if (signal != null) {
                if (typeof signal === "number") i += signal;
                continue;
              }
            }
            if (this._readSeat(lines[i], i)) continue;
          }
        }
        return this.hand;
      }
      canParse() {
        return this._gameType() != null;
      }
    };
    HandHistoryParser.prototype._handInfoRx = void 0;
    HandHistoryParser.prototype._tableInfoRx = void 0;
    HandHistoryParser.prototype._gameType = void 0;
    HandHistoryParser.prototype._seatInfoRx = void 0;
    HandHistoryParser.prototype._postRx = void 0;
    HandHistoryParser.prototype._preflopIndicatorRx = void 0;
    HandHistoryParser.prototype._streetIndicatorRx = void 0;
    HandHistoryParser.prototype._showdownIndicatorRx = void 0;
    HandHistoryParser.prototype._summaryIndicatorRx = void 0;
    HandHistoryParser.prototype._holecardsRx = void 0;
    HandHistoryParser.prototype._actionRx = void 0;
    HandHistoryParser.prototype._collectRx = void 0;
    HandHistoryParser.prototype._betReturnedRx = void 0;
    HandHistoryParser.prototype._showRx = void 0;
    HandHistoryParser.prototype._muckRx = void 0;
    HandHistoryParser.prototype._finishRx = void 0;
    HandHistoryParser.prototype._summarySinglePotRx = void 0;
    HandHistoryParser.prototype._summarySplitPotRx = void 0;
    HandHistoryParser.prototype._summaryBoardRx = void 0;
    HandHistoryParser.prototype._summaryMuckedRx = void 0;
    HandHistoryParser.prototype._summaryCollectedRx = void 0;
    HandHistoryParser.prototype._summaryShowedWonRx = void 0;
    HandHistoryParser.prototype._summaryShowedLostRx = void 0;
    HandHistoryParser.prototype._summaryFoldedRx = void 0;
    HandHistoryParser.prototype._revealRx = void 0;
    module.exports = HandHistoryParser;
  }
});

// hhp/package/lib/holdem/pokerstars.js
var require_pokerstars = __commonJS({
  "C:/Users/YX/AppData/Local/Temp/holdem-js-parser-audit/hhp/package/lib/holdem/pokerstars.js"(exports) {
    "use strict";
    var priceFreeroll = require_tweaks().priceFreeroll;
    var roomGameID = (
      // PokerStars Hand #149651992548:
      // PokerStars Zoom Hand #164181769033:
      "^(PokerStars) (?:Zoom )?(?:Hand|Game) #(\\d+): +"
    );
    var tournamentID = (
      // Tournament #1495192630,
      "Tournament #(\\d+), "
    );
    var tournamentBuyIn = (
      // $0.91+$0.09
      "([$|\u20AC])((?:[\\d]+\\.\\d+)|(?:[\\d]+))\\+([$|\u20AC])((?:[\\d]+\\.\\d+)|(?:[\\d]+)).+"
    );
    var cashGameBlinds = (
      // ($0.02/$0.05)
      "\\(([$|\u20AC])([^/]+)\\/[$|\u20AC]([^)]+)\\)"
    );
    var pokerType = (
      // USD Hold'em No Limit -
      "(Hold'em) +(No Limit) -? *"
    );
    var tournamentLevel = (
      // Level XI (400/800)
      "Level ([^(]+)\\(([^/]+)/([^)]+)\\)(?: - ){0,1}"
    );
    var date = (
      // 2016/03/01
      "[^\\d]*(\\d{4}).(\\d{2}).(\\d{2})"
    );
    var time = (
      // 1:29:41 ET
      // 23:37:43 CET [2018/03/09 17:37:43 ET]
      "[^\\d]*([^:]+):([^:]+):([^\\s]+) ([^\\s]*).*"
    );
    var tournamentInfo = new RegExp(
      roomGameID + tournamentID + tournamentBuyIn + pokerType + tournamentLevel + date + time + "$"
    );
    var tournamentInfoIdxs = {
      room: 1,
      handid: 2,
      gameno: 3,
      currency: 4,
      donation: 5,
      rake: 7,
      pokertype: 8,
      limit: 9,
      level: 10,
      sb: 11,
      bb: 12,
      year: 13,
      month: 14,
      day: 15,
      hour: 16,
      min: 17,
      sec: 18,
      timezone: 19
    };
    var cashGameInfo = new RegExp(
      roomGameID + pokerType + cashGameBlinds + "[ -]*" + date + time + "$"
    );
    var cashGameInfoIdxs = {
      room: 1,
      handid: 2,
      pokertype: 3,
      limit: 4,
      currency: 5,
      sb: 6,
      bb: 7,
      year: 8,
      month: 9,
      day: 10,
      hour: 11,
      min: 12,
      sec: 13,
      timezone: 14
    };
    var tournamentTable = /^Table '\d+ (\d+)' (\d+)-max Seat #(\d+) is.+button$/i;
    var tournamentTableIdxs = {
      tableno: 1,
      maxseats: 2,
      button: 3
    };
    var cashGameTable = /^Table '([^']+)' (\d+)-max Seat #(\d+) is.+button$/i;
    var cashGameTableIdxs = {
      tableno: 1,
      maxseats: 2,
      button: 3
    };
    var HandHistoryParser = require_base();
    var HoldemPokerStarsParser = class extends HandHistoryParser {
      _handInfoRx(gameType) {
        switch (gameType.toLowerCase()) {
          case "tournament":
            return { rx: tournamentInfo, idxs: tournamentInfoIdxs };
          case "cashgame":
            return { rx: cashGameInfo, idxs: cashGameInfoIdxs };
          default:
            throw new Error("Unknown game type " + gameType);
        }
      }
      _tableRx(gameType) {
        switch (gameType.toLowerCase()) {
          case "tournament":
            return { rx: tournamentTable, idxs: tournamentTableIdxs };
          case "cashgame":
            return { rx: cashGameTable, idxs: cashGameTableIdxs };
          default:
            throw new Error("Unknown game type " + gameType);
        }
      }
      _gameType() {
        if (this._cachedGameType) return this._cachedGameType;
        const lines = this._lines;
        for (var i = 0; i < lines.length && lines[i].length; i++) {
          var line = priceFreeroll(lines[i]);
          if (tournamentInfo.test(line)) {
            this._cachedGameType = "tournament";
            return this._cachedGameType;
          }
          if (cashGameInfo.test(line)) {
            this._cachedGameType = "cashgame";
            return this._cachedGameType;
          }
        }
        return null;
      }
    };
    HoldemPokerStarsParser.prototype._seatInfoRx = /^Seat (\d+): (.+)\([$|€]?([^ ]+) in chips(?:, .+? bounty)?\)( .+sitting out)?$/i;
    HoldemPokerStarsParser.prototype._postRx = /^([^:]+): posts (?:the )?(ante|small blind|big blind) [$|€]?([^ ]+)$/i;
    HoldemPokerStarsParser.prototype._preflopIndicatorRx = /^\*\*\* HOLE CARDS \*\*\*$/i;
    HoldemPokerStarsParser.prototype._streetIndicatorRx = /^\*\*\* (FLOP|TURN|RIVER) \*\*\*[^[]+\[(..) (..) (..)(?: (..))?](?: \[(..)])?$/i;
    HoldemPokerStarsParser.prototype._showdownIndicatorRx = /^\*\*\* SHOW DOWN \*\*\*$/i;
    HoldemPokerStarsParser.prototype._summaryIndicatorRx = /^\*\*\* SUMMARY \*\*\*$/i;
    HoldemPokerStarsParser.prototype._holecardsRx = /^Dealt to ([^[]+) \[(..) (..)]$/i;
    HoldemPokerStarsParser.prototype._actionRx = /^([^:]+): (raises|bets|calls|checks|folds) ?[$|€]?([^ ]+)?(?: to [$|€]?([^ ]+))?(.+all-in)?$/i;
    HoldemPokerStarsParser.prototype._collectRx = /^(.+) collected [$|€]?([^ ]+) from (?:(main|side) )?pot$/i;
    HoldemPokerStarsParser.prototype._betReturnedRx = /^uncalled bet [(]?[$|€]?([^ )]+)[)]? returned to (.+)$/i;
    HoldemPokerStarsParser.prototype._showRx = /^([^:]+): shows \[(..) (..)] \(([^)]+)\)$/i;
    HoldemPokerStarsParser.prototype._muckRx = /^([^:]+): mucks hand$/i;
    HoldemPokerStarsParser.prototype._finishRx = /^(.+?) finished the tournament(?: in (\d+).+ place)?(?: and received [$|€]([^ ]+)\.)?$/i;
    HoldemPokerStarsParser.prototype._summarySinglePotRx = /^Total pot [$|€]?([^ ]+) \| Rake [$|€]?([^ ]+)$/i;
    HoldemPokerStarsParser.prototype._summarySplitPotRx = /^Total pot [$|€]?([^ ]+) Main pot [$|€]?([^ ]+)\. Side pot [$|€]?([^ ]+)\. \| Rake [$|€]?([^ ]+)$/i;
    HoldemPokerStarsParser.prototype._summaryBoardRx = /^Board \[(..)?( ..)?( ..)?( ..)?( ..)?]$/i;
    HoldemPokerStarsParser.prototype._summaryMuckedRx = /^Seat (\d+): (.+?) (?:\((button|small blind|big blind)\) )?mucked \[(..) (..)]$/i;
    HoldemPokerStarsParser.prototype._summaryCollectedRx = /^Seat (\d+): (.+?) (?:\((button|small blind|big blind)\) )?collected \([$|€]?([^)]+)\)$/i;
    HoldemPokerStarsParser.prototype._summaryShowedWonRx = /^Seat (\d+): (.+?) (?:\((button|small blind|big blind)\) )?showed \[(..) (..)] and won \([$|€]?([^)]+)\) with (.+)$/i;
    HoldemPokerStarsParser.prototype._summaryShowedLostRx = /^Seat (\d+): (.+?) (?:\((button|small blind|big blind)\) )?showed \[(..) (..)] and lost with (.+)$/i;
    HoldemPokerStarsParser.prototype._summaryFoldedRx = /^Seat (\d+): (.+?) (?:\((button|small blind|big blind)\) )?folded (before Flop|on the Flop|on the Turn|on the River)( \(didn't bet\))?$/i;
    HoldemPokerStarsParser.prototype._summaryIncludesPosition = true;
    HoldemPokerStarsParser.prototype._revealRx = null;
    exports.canParse = function canParse(lines) {
      return new HoldemPokerStarsParser(lines).canParse();
    };
    exports.parse = function parse(lines, infoOnly) {
      return new HoldemPokerStarsParser(lines, infoOnly).parse();
    };
    exports.create = function create(lines, infoOnly) {
      return new HoldemPokerStarsParser(lines, infoOnly);
    };
  }
});

// pokerstars-entry.mjs
var import_pokerstars = __toESM(require_pokerstars(), 1);
function parsePokerStarsLines(lines) {
  return import_pokerstars.default.canParse(lines) ? import_pokerstars.default.parse(lines) : null;
}
export {
  parsePokerStarsLines
};
