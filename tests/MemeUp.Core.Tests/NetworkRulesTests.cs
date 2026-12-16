using System.Net;
using MemeUp.Core.Storage;

namespace MemeUp.Core.Tests;

public sealed class NetworkRulesTests
{
    [Theory]
    [InlineData("127.0.0.1")]
    [InlineData("10.1.2.3")]
    [InlineData("172.16.0.1")]
    [InlineData("172.31.255.255")]
    [InlineData("192.168.1.10")]
    [InlineData("169.254.169.254")] // cloud metadata endpoint
    [InlineData("100.64.0.1")] // carrier-grade NAT
    [InlineData("0.0.0.0")]
    [InlineData("224.0.0.1")]
    [InlineData("255.255.255.255")]
    [InlineData("::1")]
    [InlineData("fe80::1")]
    [InlineData("fd00::1")] // unique local
    [InlineData("::ffff:127.0.0.1")] // IPv4-mapped loopback
    [InlineData("::ffff:10.0.0.1")]
    [InlineData("2001:db8::1")] // documentation
    public void Internal_and_special_addresses_are_not_public(string address) =>
        Assert.False(NetworkRules.IsPublic(IPAddress.Parse(address)));

    [Theory]
    [InlineData("1.1.1.1")]
    [InlineData("195.201.174.109")]
    [InlineData("172.32.0.1")] // just outside 172.16/12
    [InlineData("2606:4700:4700::1111")]
    public void Ordinary_internet_addresses_are_public(string address) =>
        Assert.True(NetworkRules.IsPublic(IPAddress.Parse(address)));
}
