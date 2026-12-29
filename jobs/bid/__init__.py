"""Bidding feature for authorized Xuanjun project sessions."""
from .service import BidService
from .store import Store
from .http_app import make_app
from .sources import build_sources

def create_bid_app(*,database,resolve_context,authorize,sources=None,assistant=None):
    feeds=build_sources(sources) if sources else {}
    service=BidService(Store(database),authorize,sources=feeds,assistant=assistant)
    return make_app(service,resolve_context)
